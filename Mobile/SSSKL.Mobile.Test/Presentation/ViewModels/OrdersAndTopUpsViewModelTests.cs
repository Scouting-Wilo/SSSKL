using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using NSubstitute;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class OrdersAndTopUpsViewModelTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private CurrentUserService _currentUser = null!;

    [TestInitialize]
    public void Setup()
    {
        _currentUser = new CurrentUserService(_api);
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik", Saldo = -1.5m });
    }

    private OrdersViewModel Orders() => new(_api, _currentUser, _dialogs, NullLogger<OrdersViewModel>.Instance);

    private static OrderItem Order(string product = "Bier") => new()
    {
        Id = Guid.NewGuid(), ProductName = product, Amount = 2, Paid = 3m, CreatedOn = new DateTime(2026, 11, 11, 9, 30, 0)
    };

    private void ReturnOrders(int skip, IReadOnlyList<OrderItem> items, int total) =>
        _api.GetPersonalOrdersAsync(skip, PagedListViewModel<OrderRow>.PageSize, Arg.Any<CancellationToken>())
            .Returns(new Page<OrderItem> { Items = items, TotalCount = total });

    [TestMethod]
    public async Task Orders_Load_FormatsTheRows()
    {
        // Arrange
        ReturnOrders(0, [Order()], 1);
        var sut = Orders();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert: Amsterdam time, Dutch money.
        sut.Items.Should().ContainSingle().Which.Should().Match<OrderRow>(r =>
            r.ProductName == "Bier" && r.AmountText == "2x" && r.PaidText == "€ 3,00" && r.DateText == "11-11-2026 10:30");
        sut.HasMore.Should().BeFalse();
        sut.IsEmpty.Should().BeFalse();
    }

    [TestMethod]
    public void OrderRow_From_PicksDeleteCorrectionOrPending()
    {
        OrderRow.From(Order()).Should().Match<OrderRow>(r => r.CanDelete && !r.CanRequestCorrection && !r.CorrectionPending);
        OrderRow.From(Order() with { CanDelete = true }).CanDelete.Should().BeTrue();
        OrderRow.From(Order() with { CanDelete = false }).Should().Match<OrderRow>(r => !r.CanDelete && r.CanRequestCorrection);
        OrderRow.From(Order() with { CanDelete = false, CorrectionStatus = "Rejected" }).CanRequestCorrection.Should().BeTrue();
        OrderRow.From(Order() with { CanDelete = false, CorrectionStatus = "Pending" })
            .Should().Match<OrderRow>(r => !r.CanDelete && !r.CanRequestCorrection && r.CorrectionPending);
    }

    [TestMethod]
    public async Task Orders_RequestCorrection_SendsTheReasonAndMarksTheRow()
    {
        // Arrange
        var order = Order() with { CanDelete = false };
        ReturnOrders(0, [order], 1);
        _dialogs.PromptAsync(default!, default!, default!, default!, default!, default).ReturnsForAnyArgs("  Niet besteld ");
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.RequestCorrectionCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _api.Received(1).RequestOrderCorrectionAsync(order.Id, "Niet besteld", Arg.Any<CancellationToken>());
        sut.Items[0].CorrectionPending.Should().BeTrue();
        sut.Items[0].CanRequestCorrection.Should().BeFalse();
        await _dialogs.Received(1).ToastAsync(Texts.CorrectionSent);
    }

    [TestMethod]
    public async Task Orders_RequestCorrection_Cancelled_SendsNothing()
    {
        // Arrange
        ReturnOrders(0, [Order() with { CanDelete = false }], 1);
        _dialogs.PromptAsync(default!, default!, default!, default!, default!, default).ReturnsForAnyArgs(Task.FromResult<string?>(null));
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.RequestCorrectionCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _api.DidNotReceiveWithAnyArgs().RequestOrderCorrectionAsync(default, default!, default);
    }

    [TestMethod]
    public async Task Orders_RequestCorrection_Refused_ShowsTheApiMessage()
    {
        // Arrange
        ReturnOrders(0, [Order() with { CanDelete = false }], 1);
        _dialogs.PromptAsync(default!, default!, default!, default!, default!, default).ReturnsForAnyArgs("Niet besteld");
        _api.RequestOrderCorrectionAsync(default, default!, default)
            .ThrowsAsyncForAnyArgs(new ApiException(System.Net.HttpStatusCode.Conflict, "Voor deze bestelling loopt al een correctieverzoek."));
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.RequestCorrectionCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, "Voor deze bestelling loopt al een correctieverzoek.");
        sut.Items[0].CorrectionPending.Should().BeFalse();
    }

    [TestMethod]
    public async Task Orders_Delete_RunsTheRemovalAnimationBeforeRemovingTheRow()
    {
        // Arrange
        var order = Order();
        ReturnOrders(0, [order], 1);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);
        int? countWhileAnimating = null;
        sut.BeforeRemove = row =>
        {
            countWhileAnimating = sut.Items.Count;
            return Task.CompletedTask;
        };

        // Act
        await sut.DeleteCommand.ExecuteAsync(sut.Items[0]);

        // Assert: the row was still there while it animated, then removed.
        await _api.Received(1).DeleteOrderAsync(order.Id, Arg.Any<CancellationToken>());
        countWhileAnimating.Should().Be(1);
        sut.Items.Should().BeEmpty();
        sut.IsEmpty.Should().BeTrue();
    }

    [TestMethod]
    public async Task Orders_Delete_AnimationFails_StillRemovesTheRow()
    {
        // Arrange
        ReturnOrders(0, [Order()], 1);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.BeforeRemove = _ => Task.FromException(new InvalidOperationException("no handler"));

        // Act
        await sut.DeleteCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        sut.Items.Should().BeEmpty();
        await _dialogs.Received(1).ToastAsync(Texts.OrderDeleted);
    }

    [TestMethod]
    public async Task Orders_LoadMore_AppendsUntilTheTotal()
    {
        // Arrange
        var first = Enumerable.Range(0, 20).Select(_ => Order()).ToList();
        ReturnOrders(0, first, 21);
        ReturnOrders(20, [Order("Cola")], 21);
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.HasMore.Should().BeTrue();

        // Act
        await sut.LoadMoreCommand.ExecuteAsync(null);

        // Assert
        sut.Items.Should().HaveCount(21);
        sut.HasMore.Should().BeFalse();
    }

    [TestMethod]
    public async Task Orders_Delete_Confirmed_RemovesItAndRefreshesTheSaldo()
    {
        // Arrange
        var order = Order();
        ReturnOrders(0, [order], 1);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.DeleteCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _dialogs.Received(1).ConfirmAsync(Texts.ConfirmDeleteOrderTitle, Texts.ConfirmDeleteOrder("Bier"), Texts.Delete, Texts.Cancel);
        await _api.Received(1).DeleteOrderAsync(order.Id, Arg.Any<CancellationToken>());
        sut.Items.Should().BeEmpty();
        sut.IsEmpty.Should().BeTrue();
        _currentUser.User.Should().NotBeNull("the saldo is reloaded");
    }

    [TestMethod]
    public async Task Orders_Delete_Declined_KeepsIt()
    {
        // Arrange
        ReturnOrders(0, [Order()], 1);
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.DeleteCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _api.DidNotReceiveWithAnyArgs().DeleteOrderAsync(default, default);
        sut.Items.Should().HaveCount(1);
    }

    [TestMethod]
    public async Task Orders_Delete_Fails_ShowsTheReasonAndKeepsIt()
    {
        // Arrange
        ReturnOrders(0, [Order()], 1);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        _api.DeleteOrderAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(System.Net.HttpStatusCode.Forbidden, "Niet toegestaan"));
        var sut = Orders();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.DeleteCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, "Niet toegestaan");
        sut.Items.Should().HaveCount(1);
    }

    private static readonly DateTime Now = new(2026, 7, 2, 10, 0, 0, DateTimeKind.Utc);

    private TopUpsViewModel TopUps()
    {
        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(new DateTimeOffset(Now));
        return new TopUpsViewModel(_api, _currentUser, _dialogs, time, _clipboard, _launcher, _navigator, NullLogger<TopUpsViewModel>.Instance);
    }

    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();

    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IExternalLauncher _launcher = Substitute.For<IExternalLauncher>();

    private static SaldoHistoryEntry OrderLine(bool? canDelete, string? correction = null) => new()
    {
        Id = Guid.NewGuid(), Kind = "order", CreatedOn = Now, Amount = -1.5m, ProductName = "Cola", Quantity = 1,
        CanDelete = canDelete, CorrectionStatus = correction
    };

    [TestMethod]
    public void SaldoHistoryRow_RefundAndRefundedOrder()
    {
        var refund = SaldoHistoryRow.From(new SaldoHistoryEntry { Kind = "refund", CreatedOn = Now, Amount = 3m, ProductName = "Bier", Quantity = 2 }, Now);
        refund.Title.Should().Be("Teruggestort: 2× Bier");
        refund.IsIncoming.Should().BeTrue();
        refund.IsActionable.Should().BeFalse();

        var refunded = SaldoHistoryRow.From(OrderLine(false, "Approved") with { Refunded = true }, Now);
        refunded.IsRefunded.Should().BeTrue();
        refunded.Description.Should().Contain("Teruggestort");
        refunded.IsActionable.Should().BeFalse();
        SaldoHistoryRow.From(OrderLine(false, "Pending"), Now).IsCorrectionPending.Should().BeTrue();

        // An older API sends no canDelete: nothing to tap.
        SaldoHistoryRow.From(OrderLine(null), Now).IsActionable.Should().BeFalse();
        SaldoHistoryRow.From(OrderLine(false, "Pending"), Now).CanRequestCorrection.Should().BeFalse();
        SaldoHistoryRow.From(OrderLine(false, "Rejected"), Now).CanRequestCorrection.Should().BeTrue();
    }

    [TestMethod]
    public async Task TopUps_OpenRow_DeletesAnOrderThatCanStillBeDeleted()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, OrderLine(true));
        _dialogs.ActionSheetAsync(Texts.SaldoOrderActions, Texts.Cancel, Texts.Delete).Returns(Texts.Delete);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);
        var id = sut.Items[0].Id;

        // Act
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _api.Received(1).DeleteOrderAsync(id, Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync(Texts.OrderDeleted);
    }

    [TestMethod]
    public async Task TopUps_OpenRow_AsksForACorrectionOfAnOlderOrder()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, OrderLine(false));
        _dialogs.ActionSheetAsync(Texts.SaldoOrderActions, Texts.Cancel, null, Texts.SaldoOrderWrong).Returns(Texts.SaldoOrderWrong);
        _dialogs.PromptAsync(default!, default!, default!, default!, default!, default).ReturnsForAnyArgs("Niet besteld");
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);
        var id = sut.Items[0].Id;

        // Act
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _api.Received(1).RequestOrderCorrectionAsync(id, "Niet besteld", Arg.Any<CancellationToken>());
        sut.Items[0].CorrectionStatus.Should().Be("Pending");
        sut.Items[0].IsCorrectionPending.Should().BeTrue();
        sut.Items[0].CanRequestCorrection.Should().BeFalse();
    }

    [TestMethod]
    public async Task TopUps_Instructions_LoadOpenWhenNegativeAndCopyTheIban()
    {
        // Arrange
        _api.GetSaldoHistoryAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<SaldoHistoryFilter>(), Arg.Any<CancellationToken>())
            .Returns(new SaldoHistoryPage { CurrentSaldo = -2m });
        _api.GetTopUpInstructionsAsync(Arg.Any<CancellationToken>()).Returns(new TopUpInstructions
        {
            Configured = true, Iban = "NL91 ABNA 0417 1643 00", AccountName = "Wilo", PaymentLink = "https://bunq.me/wilo"
        });
        var sut = TopUps();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);
        await sut.CopyIbanCommand.ExecuteAsync(null);
        await sut.OpenPaymentLinkCommand.ExecuteAsync(null);

        // Assert
        sut.HasInstructions.Should().BeTrue();
        sut.IsInstructionsOpen.Should().BeTrue();
        sut.AccountNameText.Should().Be("Ten name van Wilo");
        await _clipboard.Received(1).SetTextAsync("NL91ABNA0417164300");
        await _launcher.Received(1).OpenAsync(new Uri("https://bunq.me/wilo"));
    }

    [TestMethod]
    public async Task TopUps_Instructions_ShowTheTextAndFoldOpenOnTap()
    {
        // Arrange: a positive saldo keeps them folded; an http link is not offered.
        ReturnHistory(SaldoHistoryFilter.All);
        _api.GetTopUpInstructionsAsync(Arg.Any<CancellationToken>()).Returns(new TopUpInstructions
        {
            Configured = true, Text = "Maak het over naar de penningmeester.", PaymentLink = "http://example.org/pay"
        });
        var sut = TopUps();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.IsInstructionsOpen.Should().BeFalse();
        sut.HasInstructionsText.Should().BeTrue();
        sut.InstructionsText.Should().Be("Maak het over naar de penningmeester.");
        sut.HasIban.Should().BeFalse();
        sut.HasAccountName.Should().BeFalse();
        sut.HasPaymentLink.Should().BeFalse();

        sut.ToggleInstructionsCommand.Execute(null);
        sut.IsInstructionsOpen.Should().BeTrue();

        await sut.CopyIbanCommand.ExecuteAsync(null);
        await sut.OpenPaymentLinkCommand.ExecuteAsync(null);
        await _clipboard.DidNotReceiveWithAnyArgs().SetTextAsync(default!);
        await _launcher.DidNotReceiveWithAnyArgs().OpenAsync(default!);
    }

    [TestMethod]
    public async Task TopUps_Instructions_FailToLoad_KeepThePage()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, OrderLine(true));
        _api.GetTopUpInstructionsAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = TopUps();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.HasLoadError.Should().BeFalse();
        sut.Items.Should().ContainSingle();
        sut.HasInstructions.Should().BeFalse();
    }

    [TestMethod]
    public async Task TopUps_OpenRow_IgnoresLinesWithoutActions()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "topUp", CreatedOn = Now, Amount = 5m });
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _dialogs.DidNotReceiveWithAnyArgs().ActionSheetAsync(default!, default!, default, default!);
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    public async Task TopUps_OpenRow_PendingCorrection_SaysItIsWaiting()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, OrderLine(false, "Pending"));
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _dialogs.Received(1).AlertAsync(sut.Items[0].Title, Texts.SaldoOrderCorrectionPending);
        await _api.DidNotReceiveWithAnyArgs().RequestOrderCorrectionAsync(default, default!, default);
    }

    [TestMethod]
    public async Task TopUps_OpenRow_DeleteDeclined_KeepsTheOrder()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, OrderLine(true));
        _dialogs.ActionSheetAsync(Texts.SaldoOrderActions, Texts.Cancel, Texts.Delete).Returns(Texts.Delete);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(false);
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _api.DidNotReceiveWithAnyArgs().DeleteOrderAsync(default, default);
    }

    [TestMethod]
    public async Task TopUps_OpenRow_DeleteRefused_ShowsTheApiMessage()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, OrderLine(true));
        _dialogs.ActionSheetAsync(Texts.SaldoOrderActions, Texts.Cancel, Texts.Delete).Returns(Texts.Delete);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        _api.DeleteOrderAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(System.Net.HttpStatusCode.Conflict, "Te laat om te verwijderen"));
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, "Te laat om te verwijderen");
        await _dialogs.DidNotReceive().ToastAsync(Texts.OrderDeleted);
    }

    [TestMethod]
    public async Task TopUps_OpenRow_CorrectionCancelledOrFailed_LeavesTheRow()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, OrderLine(false));
        _dialogs.ActionSheetAsync(Texts.SaldoOrderActions, Texts.Cancel, null, Texts.SaldoOrderWrong).Returns(Texts.SaldoOrderWrong);
        _dialogs.PromptAsync(default!, default!, default!, default!, default!, default).ReturnsForAnyArgs(" ", "Niet besteld");
        _api.RequestOrderCorrectionAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act: first an empty reason, then one that fails to send.
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);
        await sut.OpenRowCommand.ExecuteAsync(sut.Items[0]);

        // Assert
        await _api.Received(1).RequestOrderCorrectionAsync(Arg.Any<Guid>(), "Niet besteld", Arg.Any<CancellationToken>());
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.CorrectionFailed);
        sut.Items[0].CorrectionStatus.Should().BeNull();
    }

    private void ReturnHistory(SaldoHistoryFilter filter, params SaldoHistoryEntry[] items) =>
        _api.GetSaldoHistoryAsync(Arg.Is(0), Arg.Any<int>(), filter, Arg.Any<CancellationToken>()).Returns(new SaldoHistoryPage
        {
            Items = items,
            TotalCount = items.Length,
            CurrentSaldo = 12.5m
        });

    [TestMethod]
    public async Task TopUps_Load_ShowsEveryKindWithTheBalanceAndTheSaldo()
    {
        // Arrange: 12:00 UTC is 14:00 in Amsterdam in July; "now" is the next day.
        var at = new DateTime(2026, 7, 1, 12, 0, 0);
        ReturnHistory(SaldoHistoryFilter.All,
            new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "transferIn", CreatedOn = at, Amount = 2m, OtherUserName = "Bram J", Description = "Pizza", BalanceAfter = 12.5m },
            new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "order", CreatedOn = at, Amount = -1.2m, ProductName = "Bier", Quantity = 2, OtherUserName = "Anna V", BalanceAfter = 10.5m },
            new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "charge", CreatedOn = at, Amount = -5m, Description = "Contributie", BalanceAfter = 11.7m },
            new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "topUp", CreatedOn = new DateTime(2026, 6, 20, 12, 0, 0), Amount = 20m, BalanceAfter = 16.7m },
            new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "transferOut", CreatedOn = at, Amount = -3m, OtherUserName = "Bram J" });
        var sut = TopUps();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.Saldo.Should().Be("€ 12,50");
        sut.IsSaldoNegative.Should().BeFalse();
        sut.Items.Select(r => r.Title).Should().Equal("Van Bram J", "2× Bier", "Contributie", "Opwaardering", "Naar Bram J");
        sut.Items[0].Detail.Should().Be("14:00 · Pizza");
        sut.Items[0].Day.Should().Be("Gisteren");
        sut.Items[0].AmountText.Should().Be("+€ 2,00");
        sut.Items[0].IsIncoming.Should().BeTrue();
        sut.Items[1].Detail.Should().Be("14:00 · besteld door Anna V");
        sut.Items[1].AmountText.Should().Be("−€ 1,20");
        sut.Items[1].BalanceText.Should().Be("Saldo € 10,50");
        sut.Items[2].Detail.Should().Be("14:00 · Afschrijving");
        sut.Items[3].Detail.Should().Be("14:00");
        sut.Items[3].Day.Should().Be("za 20 jun");
        sut.Items[4].HasBalance.Should().BeFalse();
        // Grouped by day like the SPA: yesterday's three lines form one card, 20 June one, yesterday again one.
        sut.Items.Select(r => r.Position).Should().Equal(
            SaldoHistoryRow.First, SaldoHistoryRow.Middle, SaldoHistoryRow.Last, SaldoHistoryRow.Single, SaldoHistoryRow.Single);
        sut.Items[0].Description.Should().Be("Van Bram J, +€ 2,00, Gisteren 14:00 · Pizza, Saldo € 12,50");
    }

    [TestMethod]
    public async Task TopUps_LoadMore_ContinuesTheDayOfTheLastLine()
    {
        // Arrange: a full first page of one day, the next page starts on that day and then goes on to the day before.
        var at = new DateTime(2026, 7, 1, 12, 0, 0);
        SaldoHistoryEntry Line(DateTime on) => new() { Id = Guid.NewGuid(), Kind = "topUp", CreatedOn = on, Amount = 1m };
        var first = Enumerable.Range(0, PagedListViewModel<SaldoHistoryRow>.PageSize).Select(_ => Line(at)).ToArray();
        _api.GetSaldoHistoryAsync(Arg.Is(0), Arg.Any<int>(), SaldoHistoryFilter.All, Arg.Any<CancellationToken>())
            .Returns(new SaldoHistoryPage { Items = first, TotalCount = 23 });
        _api.GetSaldoHistoryAsync(Arg.Is(PagedListViewModel<SaldoHistoryRow>.PageSize), Arg.Any<int>(), SaldoHistoryFilter.All, Arg.Any<CancellationToken>())
            .Returns(new SaldoHistoryPage { Items = [Line(at), Line(at.AddDays(-1)), Line(at.AddDays(-1))], TotalCount = 23 });
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.Items[^1].IsLastInDay.Should().BeTrue();

        // Act
        await sut.LoadMoreCommand.ExecuteAsync(null);

        // Assert
        sut.Items.Should().HaveCount(23);
        sut.Items[19].Position.Should().Be(SaldoHistoryRow.Middle);
        sut.Items[20].Position.Should().Be(SaldoHistoryRow.Last);
        sut.Items[21].Position.Should().Be(SaldoHistoryRow.First);
        sut.Items[22].Position.Should().Be(SaldoHistoryRow.Last);
    }

    [TestMethod]
    public async Task TopUps_TransferButton_FollowsTheFeatureSwitchAndOpensTheTransferPage()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All);
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.ShowsTransfer.Should().BeTrue();

        // Act
        await sut.OpenTransferCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(1).OpenAsync("orders/transfer");

        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", DisabledFeatures = [AppFeatures.SaldoTransfers] });
        await sut.LoadCommand.ExecuteAsync(null);
        sut.ShowsTransfer.Should().BeFalse();
    }

    [TestMethod]
    public async Task TopUps_SetFilter_ReloadsThatList()
    {
        // Arrange
        ReturnHistory(SaldoHistoryFilter.All, new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "topUp", CreatedOn = Now, Amount = 5m });
        ReturnHistory(SaldoHistoryFilter.Orders, new SaldoHistoryEntry { Id = Guid.NewGuid(), Kind = "order", CreatedOn = Now, Amount = -1m, ProductName = "Cola" });
        var sut = TopUps();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.SetFilterCommand.ExecuteAsync(SaldoHistoryFilter.Orders);

        // Assert
        sut.Filter.Should().Be(SaldoHistoryFilter.Orders);
        sut.Items.Should().ContainSingle().Which.Title.Should().Be("1× Cola");
        sut.FilterChips.Where(c => c.IsActive).Should().ContainSingle().Which.Value.Should().Be(SaldoHistoryFilter.Orders);
        sut.FilterChips[1].Description.Should().Be("Bestellingen, geselecteerd");
        sut.ShowsFilteredNote.Should().BeTrue();
    }

    [TestMethod]
    public async Task TopUps_FirstLoadFails_ShowsTheErrorState()
    {
        // Arrange
        _api.GetSaldoHistoryAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<SaldoHistoryFilter>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));
        var sut = TopUps();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.HasLoadError.Should().BeTrue();
        sut.IsEmpty.Should().BeFalse();
        await _dialogs.DidNotReceive().AlertAsync(Arg.Any<string>(), Arg.Any<string>());
        sut.IsLoading.Should().BeFalse();

        // A retry that works clears the error
        _api.GetSaldoHistoryAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<SaldoHistoryFilter>(), Arg.Any<CancellationToken>())
            .Returns(new SaldoHistoryPage());
        await sut.LoadCommand.ExecuteAsync(null);
        sut.HasLoadError.Should().BeFalse();
        sut.IsEmpty.Should().BeTrue();
    }

    [TestMethod]
    public async Task Orders_Load_BuildsTheSpendingChart()
    {
        // Arrange: the API returns the months oldest first, with empty months filled in.
        ReturnOrders(0, [Order()], 1);
        _api.GetMonthlySpendingAsync(OrdersViewModel.SpendingMonths, Arg.Any<CancellationToken>()).Returns(
        [
            new MonthlySpending { Year = 2026, Month = 10, Total = 0m },
            new MonthlySpending
            {
                Year = 2026, Month = 11, Total = 4m, Amount = 3,
                Products = [new ProductSpending("Bier", 2, 3m), new ProductSpending("Cola", 1, 1m)],
            },
            new MonthlySpending { Year = 2026, Month = 12, Total = 2m, Amount = 1, Products = [new ProductSpending("Bier", 1, 2m)] },
        ]);
        var sut = Orders();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.HasSpending.Should().BeTrue();
        sut.SpendingYearText.Should().Be(Texts.MonthlySpendingYear("€ 6,00"));
        sut.SpendingBars.Select(b => b.Label).Should().Equal("O", "N", "D");
        sut.SpendingBars.Select(b => b.BarHeight).Should().Equal(2, SpendingBar.MaxHeight, SpendingBar.MaxHeight / 2);
        sut.SpendingBars[0].DetailText.Should().Be(Texts.MonthlySpendingNone);
        sut.SpendingBars[1].DetailText.Should().Be("2x Bier, 1x Cola");
        sut.SpendingBars[1].Description.Should().Be("november 2026: € 4,00");
        sut.SelectedBar.Should().Be(sut.SpendingBars[2]);

        sut.SelectBarCommand.Execute(sut.SpendingBars[1]);
        sut.SelectedBar.Should().Be(sut.SpendingBars[1]);
    }

    [TestMethod]
    public async Task Orders_Load_HidesTheChartWithoutSpending()
    {
        ReturnOrders(0, [], 0);
        _api.GetMonthlySpendingAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns([new MonthlySpending { Year = 2026, Month = 12 }]);
        var sut = Orders();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.HasSpending.Should().BeFalse();
    }

    [TestMethod]
    public async Task Orders_Load_KeepsTheListWhenTheChartFails()
    {
        ReturnOrders(0, [Order()], 1);
        _api.GetMonthlySpendingAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = Orders();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.HasSpending.Should().BeFalse();
        sut.HasLoadError.Should().BeFalse();
        sut.Items.Should().ContainSingle();
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }
}
