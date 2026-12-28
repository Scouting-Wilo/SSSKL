using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

/// <summary>The bulk deletes of the data retention cleanup: strictly before the cutoff, never on or after it.</summary>
[TestClass]
public class RetentionRepositoryTests : RepositoryTest
{
    private static readonly DateTime Cutoff = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private MockDbContextFactory _factory = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Init()
    {
        InitializeDatabase();
        _factory = new MockDbContextFactory(GetOptions());
    }

    [TestCleanup]
    public void Cleanup() => CleanupDatabase();

    private async Task Seed(Action<ApplicationDbContext> add)
    {
        await using var context = await _factory.CreateDbContextAsync();
        add(context);
        await context.SaveChangesAsync();
    }

    [TestMethod]
    public async Task Notifications_DeletesReadAndUnreadBeforeTheCutoff()
    {
        await Seed(c => c.Notification.AddRange(
            Notification("old unread", Cutoff.AddTicks(-1), read: false),
            Notification("old read", Cutoff.AddDays(-30), read: true),
            Notification("at cutoff", Cutoff, read: true),
            Notification("new", Cutoff.AddDays(1), read: false)));

        await using var context = await _factory.CreateDbContextAsync();
        var deleted = await new NotificationRepository(context).DeleteCreatedBefore(Cutoff);

        deleted.Should().Be(2);
        (await context.Notification.Select(n => n.Title).ToListAsync(TestContext.CancellationToken)).Should().BeEquivalentTo(["at cutoff", "new"]);
    }

    [TestMethod]
    public async Task AuditEntries_DeletesBeforeTheCutoff()
    {
        var sut = new AuditRepository(_factory);
        await sut.Create(new AuditEntry { Action = "TopUp.Created", TargetType = "TopUp", TargetName = "old", CreatedOn = Cutoff.AddTicks(-1) });
        await sut.Create(new AuditEntry { Action = "TopUp.Created", TargetType = "TopUp", TargetName = "at cutoff", CreatedOn = Cutoff });

        (await sut.DeleteCreatedBefore(Cutoff)).Should().Be(1);

        await using var context = await _factory.CreateDbContextAsync();
        (await context.AuditEntry.Select(e => e.TargetName).ToListAsync(TestContext.CancellationToken)).Should().Equal("at cutoff");
    }

    [TestMethod]
    public async Task PushTokens_DeletesTokensNotUpdatedSinceTheCutoff()
    {
        await Seed(c => c.DevicePushToken.AddRange(
            new DevicePushToken { UserId = TestUser.Id, Token = "stale", CreatedOn = Cutoff.AddDays(-400), UpdatedOn = Cutoff.AddTicks(-1) },
            // Created long ago but registered again since: kept.
            new DevicePushToken { UserId = TestUser.Id, Token = "active", CreatedOn = Cutoff.AddDays(-400), UpdatedOn = Cutoff },
            new DevicePushToken { UserId = TestUser.Id, Token = "new", CreatedOn = Cutoff.AddDays(1), UpdatedOn = Cutoff.AddDays(1) }));

        (await new DevicePushTokenRepository(_factory).DeleteNotUpdatedSince(Cutoff)).Should().Be(1);

        await using var context = await _factory.CreateDbContextAsync();
        (await context.DevicePushToken.Select(t => t.Token).ToListAsync(TestContext.CancellationToken)).Should().BeEquivalentTo(["active", "new"]);
    }

    [TestMethod]
    public async Task UnconfirmedAccounts_OnlyOldOnesWithoutHistory()
    {
        var old = Cutoff.AddTicks(-1);
        await Seed(c =>
        {
            c.Users.AddRange(
                User("candidate", old),
                User("at-cutoff", Cutoff),
                User("confirmed", old, confirmed: true),
                User("has-saldo", old, saldo: 5m),
                User("has-order", old),
                User("placed-order", old),
                User("has-topup", old),
                User("quote-author", old));
        });
        await Seed(c =>
        {
            var order = new Order { ProductNaam = "Bier", Amount = 1, Paid = 0m, CreatedOn = old, User = c.Users.Single(u => u.Id == "has-order") };
            var placed = new Order { ProductNaam = "Bier", Amount = 1, Paid = 0m, CreatedOn = old, User = c.Users.Single(u => u.Id == TestUser.Id), PlacedById = "placed-order" };
            var topUp = new TopUp { Saldo = 0m, CreatedOn = old, User = c.Users.Single(u => u.Id == "has-topup") };
            var quote = new Quote { Text = "Hoi", CreatedById = TestUser.Id, DateSaid = old };
            quote.Authors.Add(new QuoteAuthor { ApplicationUserId = "quote-author" });
            c.Order.AddRange(order, placed);
            c.TopUp.Add(topUp);
            c.Quote.Add(quote);
        });

        var ids = await new ApplicationUserRepository(_factory).GetUnconfirmedIdsWithoutHistory(Cutoff);

        ids.Should().Equal("candidate");
    }

    [TestMethod]
    public async Task HasHistory_LooksAtSaldoOrdersAndTopUps()
    {
        var old = Cutoff.AddDays(-1);
        await Seed(c =>
        {
            c.Users.AddRange(User("clean", old), User("with-saldo", old, saldo: 1m), User("with-topup", old));
        });
        await Seed(c => c.TopUp.Add(new TopUp { Saldo = 0m, CreatedOn = old, User = c.Users.Single(u => u.Id == "with-topup") }));
        var sut = new ApplicationUserRepository(_factory);

        (await sut.HasHistory("clean")).Should().BeFalse();
        (await sut.HasHistory("with-saldo")).Should().BeTrue();
        (await sut.HasHistory("with-topup")).Should().BeTrue();
        await Assert.ThrowsAsync<NotFoundException>(() => sut.HasHistory("nobody"));
    }

    [TestMethod]
    public async Task SetOnboardingDismissed_StoresTheTime()
    {
        var on = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

        await new ApplicationUserRepository(_factory).SetOnboardingDismissed(TestUser.Id, on);

        await using var context = await _factory.CreateDbContextAsync();
        (await context.Users.SingleAsync(u => u.Id == TestUser.Id, TestContext.CancellationToken)).OnboardingDismissedOn.Should().Be(on);
    }

    private Notification Notification(string title, DateTime createdOn, bool read) => new()
    {
        UserId = TestUser.Id, Title = title, Message = "-", IsRead = read, CreatedOn = createdOn
    };

    private static ApplicationUser User(string id, DateTime createdOn, bool confirmed = false, decimal saldo = 0m) => new()
    {
        Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@example.com",
        EmailConfirmed = confirmed, Saldo = saldo, CreatedOn = createdOn
    };
}
