using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.SaldoHistory.Queries.GetSaldoHistory;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.SaldoHistory;

[TestClass]
public class GetSaldoHistoryHandlerTests
{
    private ISaldoHistoryRepository _history = null!;
    private IApplicationUserRepository _users = null!;
    private static readonly DateTime T = new(2026, 12, 1, 20, 0, 0);

    // Newest first after the merge: transfer in +2, charge -5, order -1.20, top-up +20
    private readonly List<SaldoHistoryItem> _items =
    [
        new(Guid.NewGuid(), SaldoHistorySource.TopUp, T, 20m),
        new(Guid.NewGuid(), SaldoHistorySource.Order, T.AddMinutes(1), -1.20m, "Bier", 2),
        new(Guid.NewGuid(), SaldoHistorySource.TopUp, T.AddMinutes(2), -5m, Description: "Contributie"),
        new(Guid.NewGuid(), SaldoHistorySource.Transfer, T.AddMinutes(3), 2m, OtherUserId: "bram", OtherUserName: "Bram J"),
    ];

    [TestInitialize]
    public void Setup()
    {
        _history = Substitute.For<ISaldoHistoryRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _users.GetById("me").Returns(new ApplicationUser { Id = "me", Saldo = 15.80m });
        _history.GetNewest("me", Arg.Any<int>(), Arg.Any<IReadOnlyCollection<SaldoHistorySource>?>())
            .Returns(ci => _items.Where(i => ci.ArgAt<IReadOnlyCollection<SaldoHistorySource>?>(2)?.Contains(i.Source) ?? true).ToList());
        _history.Count("me", Arg.Any<IReadOnlyCollection<SaldoHistorySource>?>()).Returns(4);
    }

    private GetSaldoHistoryHandler Handler() => new(_history, _users);

    [TestMethod]
    public async Task Handle_MergesNewestFirst_WithTheBalanceAfterEachChange()
    {
        var result = await Handler().Handle(new GetSaldoHistoryQuery("me", 0, 10), CancellationToken.None);

        result.CurrentSaldo.Should().Be(15.80m);
        result.TotalCount.Should().Be(4);
        result.Items.Select(i => i.Kind).Should().Equal("transferIn", "charge", "order", "topUp");
        result.Items.Select(i => i.BalanceAfter).Should().Equal(15.80m, 13.80m, 18.80m, 20m);
        var order = result.Items.Single(i => i.Kind == "order");
        order.Quantity.Should().Be(2);
        order.ProductName.Should().Be("Bier");
        result.Items.First().OtherUserName.Should().Be("Bram J");
        result.Items.Single(i => i.Kind == "topUp").Quantity.Should().BeNull();
    }

    [TestMethod]
    public async Task Handle_LaterPage_KeepsTheRunningBalance()
    {
        var result = await Handler().Handle(new GetSaldoHistoryQuery("me", 2, 2), CancellationToken.None);

        result.Items.Select(i => i.Kind).Should().Equal("order", "topUp");
        result.Items.Select(i => i.BalanceAfter).Should().Equal(18.80m, 20m);
        await _history.Received(1).GetNewest("me", 4, null);
    }

    [TestMethod]
    public async Task Handle_Filtered_LeavesTheBalanceOut()
    {
        var result = await Handler().Handle(new GetSaldoHistoryQuery("me", 0, 10, "topups"), CancellationToken.None);

        result.Items.Select(i => i.Kind).Should().Equal("charge", "topUp");
        result.Items.Should().OnlyContain(i => i.BalanceAfter == null);
    }

    [TestMethod]
    public async Task Handle_TransferOut_IsNegative()
    {
        _items.Add(new(Guid.NewGuid(), SaldoHistorySource.Transfer, T.AddMinutes(4), -3m, OtherUserId: "bram"));

        var result = await Handler().Handle(new GetSaldoHistoryQuery("me", 0, 1), CancellationToken.None);

        result.Items.Single().Kind.Should().Be("transferOut");
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("all")]
    [DataRow(" ALL ")]
    public void ParseFilter_All_IsNull(string? filter) =>
        GetSaldoHistoryHandler.ParseFilter(filter).Should().BeNull();

    [TestMethod]
    public void ParseFilter_Known() =>
        GetSaldoHistoryHandler.ParseFilter("transfers").Should().Equal(SaldoHistorySource.Transfer);

    [TestMethod]
    public async Task Handle_UnknownFilter_Throws()
    {
        var act = async () => await Handler().Handle(new GetSaldoHistoryQuery("me", 0, 10, "bier"), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task Handle_ClampsSkipAndTake()
    {
        await Handler().Handle(new GetSaldoHistoryQuery("me", -5, 1000), CancellationToken.None);
        await _history.Received(1).GetNewest("me", GetSaldoHistoryHandler.MaxTake, null);
    }
}
