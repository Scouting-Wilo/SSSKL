using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute.ExceptionExtensions;
using NSubstitute;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Core.Popups;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Domain.Orders;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class PosViewModelTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly string MeId = Guid.NewGuid().ToString();
    private static readonly string OtherId = Guid.NewGuid().ToString();
    private static readonly OrderProduct Beer = new(Guid.NewGuid(), "Bier", 10, 1.00m);
    private static readonly OrderProduct Cola = new(Guid.NewGuid(), "Cola", 10, 0.80m);

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IPopupPresenter _presenter = Substitute.For<IPopupPresenter>();
    private readonly IHaptics _haptics = Substitute.For<IHaptics>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly InMemoryOfflineOrderStore _store = new();
    private readonly FakeNetworkStatus _network = new();
    private OrderQueue? _queue;

    private OrderQueue Queue => _queue ??= new OrderQueue(_api, _store, _network, new CurrentUserService(_api), _time, NullLogger<OrderQueue>.Instance);

    private Task<PosViewModel> CreateLoadedSutAsync(params string[] roles) =>
        CreateLoadedSutAsync(new CurrentUser { Id = MeId, FullName = "Ik Zelf", Saldo = -2.50m, Roles = roles.Length == 0 ? [RoleNames.User] : roles });

    private async Task<PosViewModel> CreateLoadedSutAsync(CurrentUser me)
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(me);
        _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).Returns(new OrderInitialize
        {
            Products = [Beer, Cola],
            Users = [new OrderUser(OtherId, "Ander Persoon", "/api/v1/blob/profilepicture/image/1"), new OrderUser(MeId, "Ik Zelf", null)]
        });
        _api.GetUnseenAchievementsAsync(Arg.Any<CancellationToken>()).Returns([]);

        var sut = new PosViewModel(
            _api,
            new CurrentUserService(_api),
            new AchievementPopupCoordinator(_api, _presenter, new FakeTimeProvider(), NullLogger<AchievementPopupCoordinator>.Instance),
            _dialogs,
            _haptics,
            new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")),
            _time, _navigator, Queue, _store, _network, NullLogger<PosViewModel>.Instance);
        await sut.LoadAsync();
        return sut;
    }

    [TestMethod]
    public async Task LoadAsync_PutsSelfFirstAndPreselects()
    {
        // Act
        var sut = await CreateLoadedSutAsync();

        // Assert
        sut.VisibleUsers.Select(u => u.Id).Should().Equal(MeId, OtherId);
        sut.VisibleUsers[0].IsSelected.Should().BeTrue();
        sut.VisibleUsers[1].IsSelected.Should().BeFalse();
        sut.VisibleUsers[1].PictureUrl.Should().Be("https://api.test/api/v1/blob/profilepicture/image/1");
        sut.SelectedUserCount.Should().Be(1);
        sut.CanSubmit.Should().BeFalse("no product is selected yet");
        sut.SummaryText.Should().Be(Texts.PosSelectHint);
    }

    [TestMethod]
    public async Task LoadAsync_YourRowSaysJezelfWithYourSaldo()
    {
        // Act
        var sut = await CreateLoadedSutAsync();

        // Assert
        var self = sut.VisibleUsers[0];
        self.IsSelf.Should().BeTrue();
        self.Title.Should().Be(Texts.Yourself);
        self.SaldoText.Should().Be("€ -2,50");
        self.IsSaldoNegative.Should().BeTrue();
        self.Initials.Should().Be("IZ", "the avatar still shows your own initials");
        sut.VisibleUsers[1].Title.Should().Be("Ander Persoon");
        sut.VisibleUsers[1].HasSaldo.Should().BeFalse();
    }

    [TestMethod]
    public async Task UserQuery_FiltersYourOwnRowToo()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();

        // Act
        sut.UserQuery = "ander";

        // Assert
        sut.VisibleUsers.Select(u => u.Id).Should().Equal(OtherId);
        sut.UserQuery = "zelf";
        sut.VisibleUsers.Select(u => u.Id).Should().Equal(MeId);
        sut.UserQuery = "niemand";
        sut.VisibleUsers.Should().BeEmpty();
        sut.UserQuery = "";
        sut.VisibleUsers.Select(u => u.Id).Should().Equal(MeId, OtherId);
    }

    [TestMethod]
    public async Task LoadAsync_Kiosk_PreselectsNobody()
    {
        // Act
        var sut = await CreateLoadedSutAsync(RoleNames.Kiosk);

        // Assert
        sut.SelectedUserCount.Should().Be(0);
    }

    [TestMethod]
    public async Task ToggleUser_BackToOne_TurnsSplitOff()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleUserCommand.Execute(sut.VisibleUsers[1]);
        sut.Split = true;

        // Act
        sut.ToggleUserCommand.Execute(sut.VisibleUsers[1]);

        // Assert
        sut.Split.Should().BeFalse();
        sut.CanSplit.Should().BeFalse();
    }

    [TestMethod]
    public async Task Split_WithOneUser_CannotBeEnabled()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();

        // Act
        sut.Split = true;

        // Assert
        sut.Split.Should().BeFalse();
    }

    [TestMethod]
    public async Task Amount_IsClampedToRange()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();

        // Act & Assert
        sut.DecreaseAmountCommand.CanExecute(null).Should().BeFalse();
        sut.Amount = 500;
        sut.Amount.Should().Be(PosViewModel.MaxAmount);
        sut.IncreaseAmountCommand.CanExecute(null).Should().BeFalse();
        sut.Amount = -3;
        sut.Amount.Should().Be(PosViewModel.MinAmount);
    }

    [TestMethod]
    public async Task SummaryText_TwoUsersSplit_ShowsTotalAndPerPerson()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        sut.ToggleUserCommand.Execute(sut.VisibleUsers[1]);

        // Act
        sut.Split = true;

        // Assert
        sut.Summary.Should().Be(new OrderSummary(0.50m, 1.00m));
        sut.SummaryText.Should().Be($"{Texts.Total} € 1,00, € 0,50 {Texts.PerPerson}");
    }

    [TestMethod]
    public async Task SubmitAsync_SendsOrderAndResets()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[1]);
        sut.Amount = 2;

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).SubmitOrderAsync(Arg.Is<OrderSubmit>(o =>
            o.Products.SequenceEqual(new[] { Cola.Id }) &&
            o.Users.SequenceEqual(new[] { Guid.Parse(MeId) }) &&
            o.Amount == 2 && !o.Split), Arg.Is<string?>(k => !string.IsNullOrEmpty(k)), Arg.Any<CancellationToken>());
        _haptics.Received(1).Success();
        sut.ShowOrderPlaced.Should().BeTrue();
        sut.OrderPlacedDetail.Should().Be("2× Cola · € 1,60");
        sut.OrderPlacedSaldo.Should().Be(Texts.NewSaldo("€ -2,50"));
        await _api.Received(1).GetUnseenAchievementsAsync(Arg.Any<CancellationToken>());
        sut.Products.Should().OnlyContain(p => !p.IsSelected);
        sut.Amount.Should().Be(1);
        sut.SelectedUserCount.Should().Be(1);
    }

    [TestMethod]
    public async Task ProductAmounts_SecondProduct_GivesEachProductItsOwnAmount()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        var beer = sut.Products.Single(p => p.Id == Beer.Id);
        var cola = sut.Products.Single(p => p.Id == Cola.Id);
        sut.Amount = 2;

        // Act
        sut.ToggleProductCommand.Execute(beer);
        sut.ShowsSingleAmount.Should().BeTrue();
        sut.ToggleProductCommand.Execute(cola);
        cola.DecreaseQuantityCommand.Execute(null);

        // Assert
        sut.HasProductAmounts.Should().BeTrue();
        sut.ShowsSingleAmount.Should().BeFalse();
        sut.SelectedProducts.Should().Equal(beer, cola);
        beer.Quantity.Should().Be(2);
        cola.Quantity.Should().Be(1);
        // 2 × € 1,00 + 1 × € 0,80
        sut.Summary.Should().Be(new OrderSummary(2.80m, 2.80m));
    }

    [TestMethod]
    public async Task ProductAmounts_BackToOneProduct_SingleStepperTakesItsAmount()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        var beer = sut.Products.Single(p => p.Id == Beer.Id);
        var cola = sut.Products.Single(p => p.Id == Cola.Id);
        sut.ToggleProductCommand.Execute(beer);
        sut.ToggleProductCommand.Execute(cola);
        cola.IncreaseQuantityCommand.Execute(null);
        cola.IncreaseQuantityCommand.Execute(null);

        // Act
        sut.ToggleProductCommand.Execute(beer);

        // Assert
        sut.HasProductAmounts.Should().BeFalse();
        sut.Amount.Should().Be(3);
        sut.Summary.Should().Be(new OrderSummary(2.40m, 2.40m));
    }

    [TestMethod]
    public async Task SubmitAsync_DifferentAmounts_SendsProductAmounts()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        var beer = sut.Products.Single(p => p.Id == Beer.Id);
        var cola = sut.Products.Single(p => p.Id == Cola.Id);
        sut.ToggleProductCommand.Execute(beer);
        sut.ToggleProductCommand.Execute(cola);
        beer.IncreaseQuantityCommand.Execute(null);

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).SubmitOrderAsync(Arg.Is<OrderSubmit>(o =>
            o.ProductAmounts != null && o.ProductAmounts[Beer.Id] == 2 && o.ProductAmounts[Cola.Id] == 1),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
        sut.OrderPlacedDetail.Should().Be("2× Bier, Cola · € 2,80");
        sut.SelectedProducts.Should().BeEmpty();
        beer.Quantity.Should().Be(1);
    }

    [TestMethod]
    public async Task SubmitAsync_SameAmounts_SendsNoProductAmounts()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        sut.ToggleProductCommand.Execute(sut.Products[1]);
        sut.Products[0].IncreaseQuantityCommand.Execute(null);
        sut.Products[1].IncreaseQuantityCommand.Execute(null);

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).SubmitOrderAsync(Arg.Is<OrderSubmit>(o => o.ProductAmounts == null && o.Amount == 2),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task SubmitAsync_Guest_DoesNotOrder()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync(RoleNames.Guest);
        sut.ToggleProductCommand.Execute(sut.Products[0]);

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        sut.CanSubmit.Should().BeFalse();
        await _api.DidNotReceiveWithAnyArgs().SubmitOrderAsync(default!, default);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.GuestCannotOrder);
    }

    [TestMethod]
    public async Task SubmitAsync_ReadOnlyReviewer_DoesNotOrder()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync(new CurrentUser { Id = MeId, FullName = "Apple Review", Roles = [RoleNames.Reviewer], ReadOnly = true });
        sut.ToggleProductCommand.Execute(sut.Products[0]);

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        sut.CannotOrder.Should().BeTrue();
        sut.CannotOrderText.Should().Be(Texts.ReadOnlyCannotOrder);
        sut.CanSubmit.Should().BeFalse();
        await _api.DidNotReceiveWithAnyArgs().SubmitOrderAsync(default!, default);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.ReadOnlyCannotOrder);
    }

    [TestMethod]
    public async Task LoadAsync_PendingAccount_ShowsTheNoticeWithoutLoadingThePos()
    {
        // Act
        var sut = await CreateLoadedSutAsync(new CurrentUser { Id = MeId, FullName = "Nieuw Lid", Roles = [RoleNames.Guest], MembershipPending = true });

        // Assert
        sut.IsMembershipPending.Should().BeTrue();
        sut.HasLoadError.Should().BeFalse();
        sut.Products.Should().BeEmpty();
        sut.CanSubmit.Should().BeFalse();
        await _api.DidNotReceive().GetOrderInitializeAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LoadAsync_ApprovedSinceTheLastCheck_LoadsThePos()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync(new CurrentUser { Id = MeId, FullName = "Nieuw Lid", Roles = [RoleNames.Guest], MembershipPending = true });
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = MeId, FullName = "Nieuw Lid", Roles = [RoleNames.User] });

        // Act
        await sut.LoadAsync();

        // Assert
        sut.IsMembershipPending.Should().BeFalse();
        sut.Products.Should().HaveCount(2);
        await _api.Received(1).GetOrderInitializeAsync(Arg.Any<CancellationToken>());
    }

    private string?[] SentKeys() => _api.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == nameof(ISssklApi.SubmitOrderAsync))
        .Select(c => (string?)c.GetArguments()[1])
        .ToArray();

    [TestMethod]
    public async Task SubmitAsync_NoAnswer_QueuesTheOrderAndTheQueueSendsTheSameKey()
    {
        // Arrange: the answer never arrives; the queue's attempt goes through.
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        sut.ToggleUserCommand.Execute(sut.VisibleUsers.Single(u => !u.IsSelf));
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(
            _ => Task.FromException<OrderPlaced?>(new HttpRequestException("offline")),
            _ => Task.FromResult<OrderPlaced?>(null));

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert: queued, the form is free for the next person, and the confirmation says so.
        var queued = Queue.Items.Should().ContainSingle().Subject;
        queued.Key.Should().Be(SentKeys().Single());
        queued.Description.Should().Be("Bier");
        queued.People.Should().BeEquivalentTo(["Ik Zelf", "Ander Persoon"]);
        queued.Total.Should().Be(2.00m);
        sut.Products[0].IsSelected.Should().BeFalse();
        sut.SelectedUserCount.Should().Be(1);
        sut.ShowOrderPlaced.Should().BeTrue();
        sut.OrderPlacedTitle.Should().Be(Texts.OrderQueued);
        sut.IsOrderQueued.Should().BeTrue();
        sut.CanUndo.Should().BeFalse();
        sut.HasQueue.Should().BeTrue();
        sut.QueueText.Should().Be("1 bestelling wacht op verbinding");
        await _dialogs.DidNotReceive().AlertAsync(Arg.Any<string>(), Arg.Any<string>());

        // The queue sends it again with the same key.
        _time.Advance(OrderQueuePolicy.RetryDelays[0]);
        var keys = SentKeys();
        keys.Should().HaveCount(2);
        keys[1].Should().Be(keys[0]);
        Queue.Items.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SubmitAsync_Offline_QueuesWithoutTrying()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        _network.IsOnline = false;

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        SentKeys().Should().BeEmpty();
        Queue.Items.Should().ContainSingle();
        _store.Queues[MeId].Should().ContainSingle("the queue is kept on the device");
        sut.QueueText.Should().Be(Texts.QueueWaiting(1));
    }

    [TestMethod]
    public async Task SubmitAsync_WhileOrdersWait_QueuesBehindThem()
    {
        // Arrange: one order already waits.
        var sut = await CreateLoadedSutAsync();
        _network.IsOnline = false;
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(Task.FromException<OrderPlaced?>(new HttpRequestException("offline")));
        _network.IsOnline = true; // a Wi-Fi without internet: the attempts fail
        _time.Advance(TimeSpan.FromMinutes(10)); // the order still waits
        Queue.Items.Should().ContainSingle();
        _api.ClearReceivedCalls();

        // Act: the next order, while online again.
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(Task.FromResult<OrderPlaced?>(null));
        sut.ToggleProductCommand.Execute(sut.Products[1]);
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert: both sent by the queue, oldest first.
        SentKeys().Should().HaveCount(2);
        _store.Queues[MeId].Should().BeEmpty();
    }

    [TestMethod]
    public async Task LoadAsync_SavesASnapshot_AndUsesItWhenOffline()
    {
        // Arrange: loaded once (kiosk), then the app starts again without a connection.
        await CreateLoadedSutAsync(RoleNames.Kiosk);
        _store.Snapshot.Should().NotBeNull();
        _store.Snapshot!.User.Id.Should().Be(MeId);
        _api.GetMeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        _time.Advance(TimeSpan.FromHours(1));
        var sut = new PosViewModel(_api, new CurrentUserService(_api),
            new AchievementPopupCoordinator(_api, _presenter, new FakeTimeProvider(), NullLogger<AchievementPopupCoordinator>.Instance),
            _dialogs, _haptics, new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), _time, _navigator, Queue, _store, _network, NullLogger<PosViewModel>.Instance);

        // Act
        await sut.LoadAsync();

        // Assert
        sut.HasLoadError.Should().BeFalse();
        sut.Products.Should().HaveCount(2);
        sut.VisibleUsers.Should().HaveCount(2);
        sut.IsKiosk.Should().BeTrue("the snapshot remembers who is signed in");
        sut.IsOffline.Should().BeTrue();
        sut.OfflineText.Should().StartWith("Offline: laatst bijgewerkt ");
        Queue.UserId.Should().Be(MeId);

        // Orders go into the queue.
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(Task.FromException<OrderPlaced?>(new HttpRequestException("offline")));
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        sut.ToggleUserCommand.Execute(sut.VisibleUsers[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        Queue.Items.Should().ContainSingle();
    }

    [TestMethod]
    public async Task LoadAsync_SnapshotOfAnotherUser_IsNotUsed()
    {
        // Arrange
        _store.Snapshot = new PosSnapshot(new CurrentUser { Id = OtherId }, new OrderInitialize { Products = [Beer] }, _time.GetUtcNow());
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = MeId, FullName = "Ik Zelf", Roles = [RoleNames.User] });
        _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = new PosViewModel(_api, new CurrentUserService(_api),
            new AchievementPopupCoordinator(_api, _presenter, new FakeTimeProvider(), NullLogger<AchievementPopupCoordinator>.Instance),
            _dialogs, _haptics, new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), _time, _navigator, Queue, _store, _network, NullLogger<PosViewModel>.Instance);

        // Act
        await sut.LoadAsync();

        // Assert
        sut.HasLoadError.Should().BeTrue();
        sut.Products.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Queue_RefusedOrder_ShowsAsFailedWithTheApiMessage()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        _network.IsOnline = false;
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(
            Task.FromException<OrderPlaced?>(new ApiException(System.Net.HttpStatusCode.Conflict, "Onvoldoende saldo")));

        // Act
        await sut.SendQueueNowCommand.ExecuteAsync(null);

        // Assert
        var item = sut.QueueItems.Should().ContainSingle().Subject;
        item.IsFailed.Should().BeTrue();
        item.CanRetry.Should().BeTrue();
        item.Status.Should().Be("Mislukt: Onvoldoende saldo");
        sut.QueueText.Should().Be("1 bestelling mislukt");
        sut.QueueNeedsAttention.Should().BeTrue();
    }

    [TestMethod]
    public async Task Queue_TooOldOrder_AsksBeforeSendingItAgain()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        _network.IsOnline = false;
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        _time.Advance(TimeSpan.FromHours(37));
        sut.OpenQueueCommand.Execute(null);
        var item = sut.QueueItems.Single();
        item.IsStale.Should().BeTrue();
        item.Status.Should().Be(Texts.QueueStale);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(false, true);

        // Act: declined, then confirmed.
        await sut.RetryQueuedCommand.ExecuteAsync(item);
        SentKeys().Should().BeEmpty();
        await sut.RetryQueuedCommand.ExecuteAsync(item);

        // Assert
        SentKeys().Should().ContainSingle().Which.Should().Be(item.Key);
        sut.HasQueue.Should().BeFalse();
        await _dialogs.Received(1).ToastAsync(Texts.QueueSent(1));
    }

    [TestMethod]
    public async Task Queue_DeleteAsksFirst()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        _network.IsOnline = false;
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        var item = sut.QueueItems.Single();
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(false, true);

        // Act + Assert
        await sut.DeleteQueuedCommand.ExecuteAsync(item);
        sut.HasQueue.Should().BeTrue();
        await sut.DeleteQueuedCommand.ExecuteAsync(item);
        sut.HasQueue.Should().BeFalse();
        _store.Queues[MeId].Should().BeEmpty();
        SentKeys().Should().BeEmpty();
    }

    [TestMethod]
    public async Task Queue_OpenQueue_AsksThePageForTheSheet()
    {
        var sut = await CreateLoadedSutAsync();
        var raised = false;
        sut.QueueRequested += (_, _) => raised = true;

        sut.OpenQueueCommand.Execute(null);

        raised.Should().BeTrue();
    }

    [TestMethod]
    public async Task SubmitAsync_ChangedOrderOrRefusal_GetsANewKey()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(
            _ => Task.FromException<OrderPlaced?>(new ApiException(System.Net.HttpStatusCode.ServiceUnavailable, "down")),
            _ => Task.FromException<OrderPlaced?>(new ApiException(System.Net.HttpStatusCode.Conflict, "Onvoldoende saldo")),
            _ => Task.FromResult<OrderPlaced?>(null));

        // Act: a 503, then the same order with another amount (409), then the same again.
        await sut.SubmitCommand.ExecuteAsync(null);
        sut.Amount = 2;
        await sut.SubmitCommand.ExecuteAsync(null);
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        SentKeys().Distinct().Should().HaveCount(3);
    }

    [TestMethod]
    public async Task SubmitAsync_BelowMinimumSaldo_OffersTheWayToTopUp()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        _api.SubmitOrderAsync(default!, default).ReturnsForAnyArgs(Task.FromException<OrderPlaced?>(
            new ApiException(System.Net.HttpStatusCode.Conflict, "Onvoldoende saldo.", ApiException.MinimumSaldo)));
        _dialogs.ConfirmAsync(Texts.OrderFailed, "Onvoldoende saldo.", Texts.MinimumSaldoTopUp, Texts.Close).Returns(true);

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(1).OpenAsync("orders/saldo");
        await _dialogs.DidNotReceive().AlertAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public async Task SubmitAsync_ApiError_ShowsMessageAndKeepsSelection()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        _api.SubmitOrderAsync(default!, default).ReturnsForAnyArgs(Task.FromException<OrderPlaced?>(new ApiException(System.Net.HttpStatusCode.BadRequest, "Onvoldoende voorraad")));

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.OrderFailed, "Onvoldoende voorraad");
        sut.Products[0].IsSelected.Should().BeTrue();
        sut.IsSubmitting.Should().BeFalse();
    }

    [TestMethod]
    public async Task OrderPlaced_IsDismissedByANewSelection()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);

        // Act
        sut.ToggleProductCommand.Execute(sut.Products[0]);

        // Assert
        sut.ShowOrderPlaced.Should().BeFalse();
        _haptics.Received(2).Selection();
    }

    [TestMethod]
    public async Task OrderPlaced_ForSomeoneElse_ShowsNoSaldo()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        sut.ToggleUserCommand.Execute(sut.VisibleUsers.Single(u => !u.IsSelf));
        sut.ToggleUserCommand.Execute(sut.VisibleUsers.Single(u => u.IsSelf));

        // Act
        await sut.SubmitCommand.ExecuteAsync(null);

        // Assert
        sut.ShowOrderPlaced.Should().BeTrue();
        sut.OrderPlacedSaldo.Should().BeNull();
    }

    [TestMethod]
    public async Task LoadAsync_FirstLoadFails_ShowsTheErrorState()
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = MeId, FullName = "Ik Zelf", Roles = [RoleNames.User] });
        _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = new PosViewModel(_api, new CurrentUserService(_api),
            new AchievementPopupCoordinator(_api, _presenter, new FakeTimeProvider(), NullLogger<AchievementPopupCoordinator>.Instance),
            _dialogs, _haptics, new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), _time, _navigator, Queue, _store, _network, NullLogger<PosViewModel>.Instance);

        // Act
        await sut.LoadAsync();

        // Assert
        sut.HasLoadError.Should().BeTrue();
        sut.ShowSkeleton.Should().BeFalse();
        await _dialogs.DidNotReceive().AlertAsync(Arg.Any<string>(), Arg.Any<string>());
        _haptics.Received(1).Error();
    }

    [TestMethod]
    public async Task LoadAsync_RefreshFails_KeepsTheDataAndToasts()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));

        // Act
        await sut.LoadAsync();

        // Assert
        sut.HasLoadError.Should().BeFalse();
        sut.Products.Should().HaveCount(2);
        await _dialogs.Received(1).ToastAsync(Texts.RefreshFailed);
    }

    [TestMethod]
    public async Task LoadAsync_UserAndOrderDataBothFail_ObservesBothFailures()
    {
        // Arrange: nothing cached, and both requests fail (e.g. the device is offline).
        var unobserved = new List<Exception>();
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            if (e.Exception.InnerExceptions.Any(x => x.Message == "me offline"))
            {
                lock (unobserved) { unobserved.Add(e.Exception); }
            }
        }
        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            _api.GetMeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("me offline"));
            _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("order offline"));
            var sut = new PosViewModel(_api, new CurrentUserService(_api),
                new AchievementPopupCoordinator(_api, _presenter, new FakeTimeProvider(), NullLogger<AchievementPopupCoordinator>.Instance),
                _dialogs, _haptics, new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), _time, _navigator, Queue, _store, _network, NullLogger<PosViewModel>.Instance);

            // Act
            await sut.LoadAsync();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            // Assert
            sut.HasLoadError.Should().BeTrue();
            unobserved.Should().BeEmpty();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }
    }

    [TestMethod]
    public void ProductItem_PriceText_IsDutchMoney()
    {
        var sut = new ProductItemViewModel(new OrderProduct(Guid.NewGuid(), "Cola", 1, 0.8m));

        sut.PriceText.Should().Be("€ 0,80");
        sut.Description.Should().Be("Cola, € 0,80");
    }

    [TestMethod]
    public async Task LoadAsync_PutsFrequentProductsFirst()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = MeId, FullName = "Ik Zelf", Roles = [RoleNames.User] });
        _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).Returns(new OrderInitialize
        {
            Products = [Beer, Cola],
            Users = [new OrderUser(MeId, "Ik Zelf", null)],
            FrequentProductIds = [Cola.Id]
        });
        var sut = new PosViewModel(_api, new CurrentUserService(_api),
            new AchievementPopupCoordinator(_api, _presenter, new FakeTimeProvider(), NullLogger<AchievementPopupCoordinator>.Instance),
            _dialogs, _haptics, new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), _time, _navigator, Queue, _store, _network, NullLogger<PosViewModel>.Instance);

        await sut.LoadAsync();

        sut.Products.Select(p => p.Name).Should().Equal("Cola", "Bier");
        sut.Products[0].IsFrequent.Should().BeTrue();
        sut.Products[0].Description.Should().EndWith(Texts.FrequentlyOrdered);
        sut.Products[1].IsFrequent.Should().BeFalse();
    }

    [TestMethod]
    public void FrequentFirst_KeepsTheApiOrderForTheRest()
    {
        var a = new OrderProduct(Guid.NewGuid(), "A", 1, 1m);
        var b = new OrderProduct(Guid.NewGuid(), "B", 1, 1m);
        var c = new OrderProduct(Guid.NewGuid(), "C", 1, 1m);

        PosViewModel.FrequentFirst([a, b, c], [c.Id, Guid.NewGuid(), a.Id]).Select(p => p.Name).Should().Equal("C", "A", "B");
    }

    private async Task<PosViewModel> CreateSutWithCategoriesAsync(OrderInitialize data)
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = MeId, FullName = "Ik Zelf", Roles = [RoleNames.User] });
        _api.GetOrderInitializeAsync(Arg.Any<CancellationToken>()).Returns(data);
        var sut = new PosViewModel(_api, new CurrentUserService(_api),
            new AchievementPopupCoordinator(_api, _presenter, new FakeTimeProvider(), NullLogger<AchievementPopupCoordinator>.Instance),
            _dialogs, _haptics, new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), _time, _navigator, Queue, _store, _network, NullLogger<PosViewModel>.Instance);
        await sut.LoadAsync();
        return sut;
    }

    private static readonly ProductCategory Fris = new(Guid.NewGuid(), "Fris", 1);
    private static readonly ProductCategory Bieren = new(Guid.NewGuid(), "Bier", 0);

    private static OrderInitialize CategorizedData(IReadOnlyList<Guid>? frequent = null) => new()
    {
        Products =
        [
            new OrderProduct(Guid.NewGuid(), "Cola", 10, 1m, CategoryId: Fris.Id, CategoryName: "Fris"),
            new OrderProduct(Guid.NewGuid(), "Chips", 10, 1m),
            new OrderProduct(Guid.NewGuid(), "Pils", 10, 1.5m, CategoryId: Bieren.Id, CategoryName: "Bier", ImageUrl: "/api/v1/blob/product/image/1"),
            new OrderProduct(Guid.NewGuid(), "IJsthee", 10, 1m, CategoryId: Fris.Id, CategoryName: "Fris"),
        ],
        Users = [new OrderUser(MeId, "Ik Zelf", null)],
        Categories = [Fris, Bieren],
        FrequentProductIds = frequent ?? [],
    };

    [TestMethod]
    public void OrderByCategory_FollowsTheCategoryOrderAndPutsTheRestLast()
    {
        var data = CategorizedData();

        PosViewModel.OrderByCategory(data.Products, [Bieren, Fris]).Select(p => p.Name)
            .Should().Equal("Pils", "Cola", "IJsthee", "Chips");
    }

    [TestMethod]
    public async Task LoadAsync_GroupsProductsInCategoryChips()
    {
        var data = CategorizedData();
        var sut = await CreateSutWithCategoriesAsync(data with { FrequentProductIds = [data.Products[3].Id] });

        sut.ShowCategories.Should().BeTrue();
        sut.Categories.Select(c => c.Name).Should().Equal(Texts.PosCategoryAll, "Bier", "Fris", Texts.PosCategoryOther);
        sut.Categories[0].IsActive.Should().BeTrue();
        // Frequent products first, then in category order
        sut.VisibleProducts.Select(p => p.Name).Should().Equal("IJsthee", "Pils", "Cola", "Chips");
        sut.Products.Single(p => p.Name == "Pils").ImageUrl.Should().Be("https://api.test/api/v1/blob/product/image/1");
        sut.Products.Single(p => p.Name == "Cola").HasImage.Should().BeFalse();

        sut.SelectCategoryCommand.Execute(sut.Categories[2]);

        sut.VisibleProducts.Select(p => p.Name).Should().Equal("IJsthee", "Cola");
        sut.Categories[2].IsActive.Should().BeTrue();
        sut.Categories[0].IsActive.Should().BeFalse();

        sut.SelectCategoryCommand.Execute(sut.Categories[3]);
        sut.VisibleProducts.Select(p => p.Name).Should().Equal("Chips");
    }

    [TestMethod]
    public async Task SelectCategory_KeepsTheSelectionAndCountsItPerChip()
    {
        var sut = await CreateSutWithCategoriesAsync(CategorizedData());

        sut.SelectCategoryCommand.Execute(sut.Categories[1]);
        sut.ToggleProductCommand.Execute(sut.VisibleProducts.Single());
        sut.SelectCategoryCommand.Execute(sut.Categories[2]);
        sut.ToggleProductCommand.Execute(sut.VisibleProducts[0]);

        sut.SelectedProductCount.Should().Be(2);
        sut.Categories[1].SelectedCount.Should().Be(1);
        sut.Categories[2].SelectedCount.Should().Be(1);
        sut.Categories[2].Description.Should().Be("Fris, 1 gekozen, geselecteerd");
        sut.Categories[0].HasSelection.Should().BeFalse();
        sut.Summary!.Total.Should().Be(2.5m);
    }

    [TestMethod]
    public async Task LoadAsync_WithoutCategories_ShowsNoChips()
    {
        var sut = await CreateLoadedSutAsync();

        sut.ShowCategories.Should().BeFalse();
        sut.Categories.Should().BeEmpty();
        sut.VisibleProducts.Select(p => p.Name).Should().Equal("Bier", "Cola");
    }

    [TestMethod]
    public async Task LoadAsync_WithEverythingInOneCategory_ShowsNoChips()
    {
        var sut = await CreateSutWithCategoriesAsync(new OrderInitialize
        {
            Products = [new OrderProduct(Guid.NewGuid(), "Cola", 10, 1m, CategoryId: Fris.Id)],
            Users = [new OrderUser(MeId, "Ik Zelf", null)],
            Categories = [Fris, Bieren],
        });

        sut.ShowCategories.Should().BeFalse();
        sut.VisibleProducts.Should().ContainSingle();
    }

    [TestMethod]
    public void ProductItem_UntrackedStockIsNeverOutOfStock()
    {
        new ProductItemViewModel(new OrderProduct(Guid.NewGuid(), "Water", 0, 0m, TrackStock: false)).IsOutOfStock.Should().BeFalse();
        new ProductItemViewModel(new OrderProduct(Guid.NewGuid(), "Bier", 0, 1m)).IsOutOfStock.Should().BeTrue();
    }

    [TestMethod]
    public void ProductItem_ShowsLowAndSoldOutStock()
    {
        var low = new ProductItemViewModel(new OrderProduct(Guid.NewGuid(), "Bier", 3, 1m, IsLowStock: true));
        low.StockText.Should().Be("Nog 3");
        low.HasStockText.Should().BeTrue();
        low.Description.Should().Contain("nog 3");
        new ProductItemViewModel(new OrderProduct(Guid.NewGuid(), "Bier", 0, 1m)).StockText.Should().Be("Op");
        new ProductItemViewModel(new OrderProduct(Guid.NewGuid(), "Cola", 20, 1m)).HasStockText.Should().BeFalse();
        new ProductItemViewModel(new OrderProduct(Guid.NewGuid(), "Water", 0, 0m, TrackStock: false)).HasStockText.Should().BeFalse();
    }

    [TestMethod]
    public async Task Undo_AfterOrdering_UndoesThePlacedOrders()
    {
        var sut = await CreateLoadedSutAsync();
        var ids = new List<Guid> { Guid.NewGuid() };
        _api.SubmitOrderAsync(default!, default).ReturnsForAnyArgs(new OrderPlaced { OrderIds = ids, UndoUntil = _time.GetUtcNow().UtcDateTime.AddMinutes(2) });
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        sut.CanUndo.Should().BeTrue();
        sut.UndoCommand.CanExecute(null).Should().BeTrue();

        await sut.UndoCommand.ExecuteAsync(null);

        await _api.Received(1).UndoOrdersAsync(Arg.Is<IReadOnlyList<Guid>>(x => x.SequenceEqual(ids)), Arg.Any<CancellationToken>());
        sut.ShowOrderPlaced.Should().BeFalse();
        sut.CanUndo.Should().BeFalse();
        await _dialogs.Received(1).ToastAsync(Texts.OrderUndone);
    }

    [TestMethod]
    public async Task Undo_IsOfferedForTenSecondsOnly()
    {
        var sut = await CreateLoadedSutAsync();
        _api.SubmitOrderAsync(default!, default).ReturnsForAnyArgs(new OrderPlaced { OrderIds = [Guid.NewGuid()], UndoUntil = _time.GetUtcNow().UtcDateTime.AddMinutes(2) });
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);

        _time.Advance(PosViewModel.OrderPlacedDuration);
        sut.ShowOrderPlaced.Should().BeTrue("the confirmation stays longer while undo is possible");
        _time.Advance(PosViewModel.UndoDuration);

        await WaitUntilAsync(() => !sut.ShowOrderPlaced);
        sut.CanUndo.Should().BeFalse();
    }

    [TestMethod]
    public async Task Undo_NotOfferedByAnOlderApiOrPastTheDeadline()
    {
        var sut = await CreateLoadedSutAsync();
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        sut.CanUndo.Should().BeFalse("the substitute answers null, like an API without the body");

        _api.SubmitOrderAsync(default!, default).ReturnsForAnyArgs(new OrderPlaced { OrderIds = [Guid.NewGuid()], UndoUntil = _time.GetUtcNow().UtcDateTime.AddSeconds(5) });
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);
        sut.CanUndo.Should().BeFalse();
        _time.Advance(PosViewModel.OrderPlacedDuration);
        await WaitUntilAsync(() => !sut.ShowOrderPlaced);
    }

    [TestMethod]
    public async Task Kiosk_AfterAMinuteWithoutATouch_ClearsTheSelectionForTheNextPerson()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync(RoleNames.Kiosk);
        sut.Activate();
        var reset = false;
        sut.ResetForNextPerson += (_, _) => reset = true;
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        sut.ToggleUserCommand.Execute(sut.VisibleUsers[0]);
        sut.Amount = 3;
        sut.UserQuery = "Ander";

        // Act
        _time.Advance(PosViewModel.KioskResetAfter);

        // Assert
        await WaitUntilAsync(() => reset);
        sut.SelectedProductCount.Should().Be(0);
        sut.Products.Should().OnlyContain(p => !p.IsSelected);
        sut.SelectedUserCount.Should().Be(0);
        sut.Amount.Should().Be(PosViewModel.MinAmount);
        sut.UserQuery.Should().BeEmpty();
        sut.VisibleUsers.Should().HaveCount(2);
        await _navigator.DidNotReceive().ShowScreensaverAsync();
    }

    [TestMethod]
    public async Task Kiosk_ATouchRestartsTheIdleTime()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync(RoleNames.Kiosk);
        sut.Activate();
        sut.ToggleProductCommand.Execute(sut.Products[0]);

        // Act
        _time.Advance(PosViewModel.KioskResetAfter - TimeSpan.FromSeconds(1));
        sut.NoteActivity();
        _time.Advance(PosViewModel.KioskResetAfter - TimeSpan.FromSeconds(1));
        await Task.Delay(50, TestContext.CancellationToken);

        // Assert
        sut.SelectedProductCount.Should().Be(1);
    }

    [TestMethod]
    public async Task Kiosk_AfterTwoMinutesWithoutATouch_ShowsTheScreensaver()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync(RoleNames.Kiosk);
        sut.Activate();

        // Act: the second delay starts once the reset ran, so keep the clock moving until it fires.
        await WaitUntilAsync(() =>
        {
            _time.Advance(TimeSpan.FromSeconds(10));
            return _navigator.ReceivedCalls().Any(c => c.GetMethodInfo().Name == nameof(IAppNavigator.ShowScreensaverAsync));
        });

        // Assert
        _time.GetUtcNow().Should().BeOnOrAfter(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero) + PosViewModel.KioskScreensaverAfter);
    }

    [TestMethod]
    public async Task Kiosk_OffScreen_KeepsTheSelection()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync(RoleNames.Kiosk);
        sut.Activate();
        sut.ToggleProductCommand.Execute(sut.Products[0]);

        // Act
        sut.Deactivate();
        _time.Advance(PosViewModel.KioskScreensaverAfter);
        await Task.Delay(50, TestContext.CancellationToken);

        // Assert
        sut.SelectedProductCount.Should().Be(1);
        await _navigator.DidNotReceive().ShowScreensaverAsync();
    }

    [TestMethod]
    public async Task Member_NeverResetsOrShowsTheScreensaver()
    {
        // Arrange
        var sut = await CreateLoadedSutAsync();
        sut.Activate();
        sut.ToggleProductCommand.Execute(sut.Products[0]);

        // Act
        _time.Advance(PosViewModel.KioskScreensaverAfter);
        await Task.Delay(50, TestContext.CancellationToken);

        // Assert
        sut.IsKiosk.Should().BeFalse();
        sut.SelectedProductCount.Should().Be(1);
        await _navigator.DidNotReceive().ShowScreensaverAsync();
    }

    /// <summary>The hide runs as a continuation of a fake-time delay, possibly on another thread.</summary>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(10);
        }
        condition().Should().BeTrue();
    }

    [TestMethod]
    public async Task Undo_Fails_ShowsAnAlert()
    {
        var sut = await CreateLoadedSutAsync();
        _api.SubmitOrderAsync(default!, default).ReturnsForAnyArgs(new OrderPlaced { OrderIds = [Guid.NewGuid()], UndoUntil = _time.GetUtcNow().UtcDateTime.AddMinutes(2) });
        _api.UndoOrdersAsync(default!, default).ReturnsForAnyArgs(Task.FromException(new ApiException(System.Net.HttpStatusCode.Forbidden, "Forbidden")));
        sut.ToggleProductCommand.Execute(sut.Products[0]);
        await sut.SubmitCommand.ExecuteAsync(null);

        await sut.UndoCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.UndoFailed);
        sut.CanUndo.Should().BeFalse();
        sut.IsUndoing.Should().BeFalse();
        _haptics.Received(1).Error();
    }
}
