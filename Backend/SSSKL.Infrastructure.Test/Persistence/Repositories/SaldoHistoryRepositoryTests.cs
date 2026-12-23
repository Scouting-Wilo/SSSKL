using AwesomeAssertions;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

[TestClass]
public class SaldoHistoryRepositoryTests : RepositoryTest
{
    private SaldoHistoryRepository _sut = null!;
    private ApplicationUser _other = null!;
    private static readonly DateTime Start = new(2026, 12, 1, 20, 0, 0);

    [TestInitialize]
    public async Task TestInitialize()
    {
        InitializeDatabase();
        _sut = new SaldoHistoryRepository(new MockDbContextFactory(GetOptions()));
        _other = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = "bram", Name = "Bram", Surname = "Jansen", Email = "" };
        await using var context = new ApplicationDbContext(GetOptions());
        context.Users.Add(_other);
        context.Attach(TestUser);
        context.Attach(TestProduct);
        context.Order.Add(new Order { User = TestUser, ProductNaam = "Bier", Product = TestProduct, Amount = 2, Paid = 1.20m, CreatedOn = Start });
        context.Order.Add(new Order { User = TestUser, ProductNaam = "Cola", Amount = 1, Paid = 1m, PlacedById = _other.Id, CreatedOn = Start.AddMinutes(10) });
        context.Order.Add(new Order { User = _other, ProductNaam = "Bier", Amount = 1, Paid = 0.6m, CreatedOn = Start.AddMinutes(5) });
        context.TopUp.Add(new TopUp { User = TestUser, Saldo = 20m, CreatedOn = Start.AddMinutes(-60) });
        context.TopUp.Add(new TopUp { User = TestUser, Saldo = -5m, Description = "Contributie", CreatedOn = Start.AddMinutes(20) });
        context.SaldoTransfer.Add(new SaldoTransfer { SenderId = TestUser.Id, RecipientId = _other.Id, Amount = 3m, Message = "Pizza", CreatedOn = Start.AddMinutes(30) });
        context.SaldoTransfer.Add(new SaldoTransfer { SenderId = _other.Id, RecipientId = TestUser.Id, Amount = 1.5m, CreatedOn = Start.AddMinutes(40) });
        await context.SaveChangesAsync();
    }

    [TestCleanup]
    public void TestCleanup() => CleanupDatabase();

    [TestMethod]
    public async Task GetNewest_ReturnsEachSourceSignedWithNames()
    {
        var items = await _sut.GetNewest(TestUser.Id, 10, null);

        items.Should().HaveCount(6);
        items.Should().ContainSingle(i => i.Source == SaldoHistorySource.Order && i.ProductName == "Bier")
            .Which.Should().Match<SaldoHistoryItem>(i => i.Amount == -1.20m && i.Quantity == 2 && i.OtherUserId == null);
        items.Should().ContainSingle(i => i.ProductName == "Cola")
            .Which.OtherUserName.Should().Be("Bram J");
        items.Should().ContainSingle(i => i.Source == SaldoHistorySource.TopUp && i.Amount == -5m)
            .Which.Description.Should().Be("Contributie");
        items.Should().ContainSingle(i => i.Source == SaldoHistorySource.Transfer && i.Amount == -3m)
            .Which.Should().Match<SaldoHistoryItem>(i => i.OtherUserId == _other.Id && i.Description == "Pizza");
        items.Should().ContainSingle(i => i.Source == SaldoHistorySource.Transfer && i.Amount == 1.5m)
            .Which.OtherUserName.Should().Be("Bram J");
    }

    [TestMethod]
    public async Task GetNewest_TakesTheNewestPerSource()
    {
        var items = await _sut.GetNewest(TestUser.Id, 1, null);

        items.Should().HaveCount(3);
        items.Select(i => i.CreatedOn).Should().BeEquivalentTo([Start.AddMinutes(10), Start.AddMinutes(20), Start.AddMinutes(40)]);
    }

    [TestMethod]
    public async Task GetNewest_And_Count_FollowTheSources()
    {
        var orders = await _sut.GetNewest(TestUser.Id, 10, [SaldoHistorySource.Order]);

        orders.Should().OnlyContain(i => i.Source == SaldoHistorySource.Order).And.HaveCount(2);
        (await _sut.Count(TestUser.Id, [SaldoHistorySource.Order])).Should().Be(2);
        (await _sut.Count(TestUser.Id, [SaldoHistorySource.TopUp, SaldoHistorySource.Transfer])).Should().Be(4);
        (await _sut.Count(TestUser.Id, null)).Should().Be(6);
        (await _sut.Count(_other.Id, null)).Should().Be(3);
    }

    [TestMethod]
    public async Task RefundedOrders_ShowAsTheOrderAndTheRefund()
    {
        await using (var context = new ApplicationDbContext(GetOptions()))
        {
            context.OrderCorrection.Add(new OrderCorrection
            {
                UserId = TestUser.Id, ProductName = "Bier", Amount = 3, Paid = 1.80m, OrderCreatedOn = Start.AddMinutes(-30),
                Reason = "Dubbel", Status = OrderCorrectionStatus.Approved, HandledOn = Start.AddMinutes(50), AdminNote = "Klopt"
            });
            // Still pending or rejected: the order is still there, so no extra lines.
            context.OrderCorrection.Add(new OrderCorrection
            {
                UserId = TestUser.Id, ProductName = "Cola", Amount = 1, Paid = 1m, OrderCreatedOn = Start, Reason = "?",
                Status = OrderCorrectionStatus.Rejected, HandledOn = Start.AddMinutes(55)
            });
            await context.SaveChangesAsync();
        }

        var items = await _sut.GetNewest(TestUser.Id, 10, null);

        items.Should().HaveCount(8);
        items.Should().ContainSingle(i => i.Refunded)
            .Which.Should().Match<SaldoHistoryItem>(i => i.Source == SaldoHistorySource.Order && i.Amount == -1.80m && i.CreatedOn == Start.AddMinutes(-30));
        items.Should().ContainSingle(i => i.Source == SaldoHistorySource.Refund)
            .Which.Should().Match<SaldoHistoryItem>(i => i.Amount == 1.80m && i.Quantity == 3 && i.Description == "Klopt");
        (await _sut.Count(TestUser.Id, null)).Should().Be(8);
        (await _sut.Count(TestUser.Id, [SaldoHistorySource.Order])).Should().Be(3);
        (await _sut.Count(TestUser.Id, [SaldoHistorySource.Refund])).Should().Be(1);
    }

    [TestMethod]
    public async Task GetTotals_SumsThePeriodPerMember()
    {
        var totals = await _sut.GetTotals(Start.AddHours(-2), Start.AddHours(2));

        totals.Should().HaveCount(2);
        totals.Should().ContainSingle(t => t.UserId == TestUser.Id).Which.Should().Match<SaldoPeriodTotals>(t =>
            t.Items == 3 && t.Spent == 2.20m && t.ToppedUp == 20m && t.Charged == 5m && t.Received == 1.5m && t.Sent == 3m && t.Refunded == 0m);
        totals.Should().ContainSingle(t => t.UserId == _other.Id).Which.Should().Match<SaldoPeriodTotals>(t =>
            t.Items == 1 && t.Spent == 0.6m && t.Received == 3m && t.Sent == 1.5m);
    }

    [TestMethod]
    public async Task GetTotals_LeavesOutOtherPeriodsAndArchivedMembers()
    {
        await using (var context = new ApplicationDbContext(GetOptions()))
        {
            var other = await context.Users.FindAsync(_other.Id);
            other!.ArchivedOn = Start;
            await context.SaveChangesAsync();
        }

        (await _sut.GetTotals(Start.AddDays(1), Start.AddDays(2))).Should().BeEmpty();
        var totals = await _sut.GetTotals(Start.AddMinutes(-90), Start.AddMinutes(-30));
        totals.Should().ContainSingle().Which.Should().Match<SaldoPeriodTotals>(t => t.UserId == TestUser.Id && t.ToppedUp == 20m && t.Items == 0);
    }
}
