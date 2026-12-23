using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class AdminOverviewRepositoryTests : RepositoryTest
{
    private static readonly DateTime Start = new(2026, 11, 15, 20, 0, 0, DateTimeKind.Utc);
    private AdminOverviewRepository _sut = null!;

    [TestInitialize]
    public async Task TestInitialize()
    {
        InitializeDatabase();
        _sut = new AdminOverviewRepository(new MockDbContextFactory(GetOptions()));

        await using var context = new ApplicationDbContext(GetOptions());
        var roles = new[] { Roles.User, Roles.Guest, Roles.Kiosk, Roles.Reviewer }
            .ToDictionary(n => n, n => new IdentityRole(n) { Id = Guid.NewGuid().ToString(), NormalizedName = n.ToUpperInvariant() });
        context.Roles.AddRange(roles.Values);

        void Add(string id, decimal saldo, DateTime? archivedOn, params string[] roleNames)
        {
            context.Users.Add(new ApplicationUser { Id = id, UserName = id, Name = id, Surname = "X", Email = "", Saldo = saldo, ArchivedOn = archivedOn });
            foreach (var name in roleNames)
                context.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = roles[name].Id });
        }

        context.Attach(TestUser);
        TestUser.Saldo = 12m;
        context.UserRoles.Add(new IdentityUserRole<string> { UserId = TestUser.Id, RoleId = roles[Roles.User].Id });
        Add("debtor", -15m, null, Roles.User);
        Add("small-debt", -2m, null, Roles.User);
        Add("pending", 0m, null, Roles.Guest);
        Add("approved-guest", 0m, null, Roles.Guest, Roles.User);
        Add("kiosk", -50m, null, Roles.Kiosk);
        Add("reviewer", -1m, null, Roles.Reviewer);
        Add("archived", -7m, Start, []);

        context.Attach(TestProduct);
        TestProduct.TrackStock = true;
        TestProduct.Stock = 3;
        context.Product.Add(new Product { Id = Guid.NewGuid(), Name = "Water", TrackStock = false, Stock = 0 });
        context.Product.Add(new Product { Id = Guid.NewGuid(), Name = "Cola", TrackStock = true, Stock = 40 });

        context.OrderCorrection.Add(new OrderCorrection { UserId = TestUser.Id, ProductName = "Bier", Paid = 1m, Amount = 1, Status = OrderCorrectionStatus.Pending });
        context.OrderCorrection.Add(new OrderCorrection { UserId = TestUser.Id, ProductName = "Bier", Paid = 1m, Amount = 1, Status = OrderCorrectionStatus.Rejected });
        context.ProductWish.Add(new ProductWish { Name = "Ice tea", CreatedById = TestUser.Id });
        context.ProductWish.Add(new ProductWish { Name = "Chips", CreatedById = TestUser.Id, Status = ProductWishStatus.Added });

        context.Order.Add(new Order { User = TestUser, Product = TestProduct, ProductNaam = "Bier", Amount = 2, Paid = 3m, CreatedOn = Start });
        context.Order.Add(new Order { User = TestUser, ProductNaam = "Bier", Amount = 1, Paid = 1.5m, CreatedOn = Start.AddMonths(-3) });
        context.TopUp.Add(new TopUp { User = TestUser, Saldo = 20m, CreatedOn = Start });
        context.TopUp.Add(new TopUp { User = TestUser, Saldo = -5m, CreatedOn = Start.AddDays(1) });
        await context.SaveChangesAsync();
    }

    [TestCleanup]
    public void TestCleanup() => CleanupDatabase();

    [TestMethod]
    public async Task GetTodoCounts_CountsWhatWaits()
    {
        var counts = await _sut.GetTodoCounts(lowStockThreshold: 5, minimumSaldo: -5m);

        counts.PendingAccounts.Should().Be(1);
        counts.OpenCorrections.Should().Be(1);
        counts.OpenProductWishes.Should().Be(1);
        counts.LowStockProducts.Should().Be(1);
        // Only "debtor": kiosk, review and archived accounts don't order.
        counts.MembersBelowMinimum.Should().Be(1);
    }

    [TestMethod]
    public async Task GetMembersBelow_ListsDebtorsLowestFirst_ArchivedIncluded()
    {
        var members = await _sut.GetMembersBelow(0m);

        members.Select(m => m.UserId).Should().Equal("debtor", "archived", "small-debt");
        members[1].ArchivedOn.Should().NotBeNull();
    }

    [TestMethod]
    public async Task GetMembersBelow_KnowsTheLastOrder()
    {
        await using (var context = new ApplicationDbContext(GetOptions()))
        {
            var debtor = await context.Users.FindAsync("debtor");
            context.Order.Add(new Order { User = debtor!, ProductNaam = "Cola", Amount = 1, Paid = 1m, CreatedOn = Start });
            await context.SaveChangesAsync();
        }

        var members = await _sut.GetMembersBelow(0m);

        members.First(m => m.UserId == "debtor").LastOrderOn.Should().Be(Start);
        members.First(m => m.UserId == "small-debt").LastOrderOn.Should().BeNull();
    }

    [TestMethod]
    public async Task GetTotalSaldo_AddsEveryAccount()
    {
        (await _sut.GetTotalSaldo()).Should().Be(12m - 15m - 2m - 50m - 1m - 7m);
    }

    [TestMethod]
    public async Task GetOrdersAndTopUpsSince_OnlyThePeriod()
    {
        var orders = await _sut.GetOrdersSince(Start.AddDays(-1));
        var topUps = await _sut.GetTopUpsSince(Start.AddDays(-1));

        orders.Should().ContainSingle().Which.Should().Match<Contracts.Repositories.MoneyMovement>(o => o.Amount == 3m && o.Items == 2);
        topUps.Select(t => t.Amount).Should().BeEquivalentTo([20m, -5m]);
    }
}
