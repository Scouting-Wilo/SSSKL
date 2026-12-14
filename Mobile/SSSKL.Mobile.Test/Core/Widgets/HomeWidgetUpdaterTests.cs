using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Test.Core.Widgets;

[TestClass]
public class HomeWidgetUpdaterTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IHomeWidget _widget = Substitute.For<IHomeWidget>();
    private readonly FakeTimeProvider _time = new(Now);
    private readonly CurrentUserService _currentUser;
    private readonly HomeWidgetUpdater _sut;

    public HomeWidgetUpdaterTests()
    {
        _currentUser = new CurrentUserService(_api);
        _sut = new HomeWidgetUpdater(_api, _currentUser, _widget, _time, NullLogger<HomeWidgetUpdater>.Instance);
        Events();
    }

    private void Me(string id = "me", decimal saldo = 12.5m) =>
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = id, Saldo = saldo });

    private void Events(params EventItem[] events) =>
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new Page<EventItem> { Items = events, TotalCount = events.Length });

    private static EventItem Event(string title, int startInDays, string? response = EventResponse.Accepted, int hours = 3)
    {
        var start = Now.UtcDateTime.AddDays(startInDays);
        // Unspecified, like the API sends them.
        return new EventItem
        {
            Id = Guid.NewGuid(), Title = title, UserResponse = response,
            StartDateTime = DateTime.SpecifyKind(start, DateTimeKind.Unspecified),
            EndDateTime = DateTime.SpecifyKind(start.AddHours(hours), DateTimeKind.Unspecified)
        };
    }

    private HomeWidgetSnapshot? LastSaved() =>
        _widget.ReceivedCalls().LastOrDefault(c => c.GetMethodInfo().Name == nameof(IHomeWidget.Save))?.GetArguments()[0] as HomeWidgetSnapshot;

    [TestMethod]
    public async Task UserRefresh_SavesTheSaldoAndTheNextAcceptedEvent()
    {
        // Arrange
        var next = Event("Kamp", 3);
        Events(Event("Bingo", 1, response: null), Event("Quiz", 2, EventResponse.Declined), Event("Later", 10), next);
        Me(saldo: -3.5m);

        // Act
        await _currentUser.RefreshAsync();
        await _sut.RefreshEventsAsync();

        // Assert
        var saved = LastSaved();
        saved.Should().NotBeNull();
        saved!.Saldo.Should().Be(-3.5m);
        saved.UpdatedUtc.Should().Be(Now.UtcDateTime);
        saved.NextEvent.Should().Be(new HomeWidgetEvent(next.Id, "Kamp",
            DateTime.SpecifyKind(next.StartDateTime, DateTimeKind.Utc), DateTime.SpecifyKind(next.EndDateTime, DateTimeKind.Utc)));
        await _api.Received().GetEventsAsync(0, HomeWidgetUpdater.EventsToScan, true, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task UserRefresh_LooksUpEventsAtMostEveryFewMinutes()
    {
        Me();
        await _currentUser.RefreshAsync();
        await _currentUser.RefreshAsync();
        _time.Advance(HomeWidgetUpdater.EventsMaxAge - TimeSpan.FromSeconds(1));
        await _currentUser.RefreshAsync();

        await _api.Received(1).GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());

        _time.Advance(TimeSpan.FromSeconds(1));
        await _currentUser.RefreshAsync();

        await _api.Received(2).GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        _widget.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(IHomeWidget.Save)).Should().BeGreaterThanOrEqualTo(4);
    }

    [TestMethod]
    public async Task SignOut_ClearsTheWidget()
    {
        Me();
        await _currentUser.RefreshAsync();

        _currentUser.Clear();

        _widget.Received(1).Clear();
    }

    [TestMethod]
    public async Task AnotherUser_NeverSeesThePreviousEvent()
    {
        // Arrange: me with an event.
        Events(Event("Kamp", 3));
        Me("me");
        await _currentUser.RefreshAsync();
        await _sut.RefreshEventsAsync();
        LastSaved()!.NextEvent.Should().NotBeNull();

        // Act: someone else, whose events don't load.
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Throws(new HttpRequestException("offline"));
        Me("other", 1m);
        await _currentUser.RefreshAsync();

        // Assert
        var saved = LastSaved()!;
        saved.Saldo.Should().Be(1m);
        saved.NextEvent.Should().BeNull();
    }

    [TestMethod]
    public async Task EventsLoadedAfterSignOut_AreNotSaved()
    {
        // Arrange: the events answer only after the user signed out.
        Me();
        await _currentUser.RefreshAsync();
        var answer = new TaskCompletionSource<Page<EventItem>>();
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(answer.Task);
        var refresh = _sut.RefreshEventsAsync();
        _currentUser.Clear();
        _widget.ClearReceivedCalls();

        // Act
        answer.SetResult(new Page<EventItem> { Items = [Event("Kamp", 1)] });
        await refresh;

        // Assert
        _widget.DidNotReceive().Save(Arg.Any<HomeWidgetSnapshot>());
    }

    [TestMethod]
    public async Task FailingEvents_KeepTheSaldo()
    {
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Throws(new ApiException(System.Net.HttpStatusCode.InternalServerError, "boom"));
        Me(saldo: 7m);

        await _currentUser.RefreshAsync();
        await _sut.RefreshEventsAsync();

        LastSaved()!.Saldo.Should().Be(7m);
    }

    [TestMethod]
    public async Task FailingWidget_DoesNotFailTheUserRefresh()
    {
        _widget.When(w => w.Save(Arg.Any<HomeWidgetSnapshot>())).Throw(new InvalidOperationException("launcher"));
        Me();

        var refresh = () => _currentUser.RefreshAsync();

        await refresh.Should().NotThrowAsync();
    }

    [TestMethod]
    public async Task FailingWidgetClear_DoesNotFailTheSignOut()
    {
        _widget.When(w => w.Clear()).Throw(new InvalidOperationException("launcher"));
        Me();
        await _currentUser.RefreshAsync();

        var signOut = () => _currentUser.Clear();

        signOut.Should().NotThrow();
    }

    [TestMethod]
    public async Task RefreshEvents_SignedOut_DoesNothing()
    {
        await _sut.RefreshEventsAsync();

        await _api.DidNotReceive().GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
        _widget.DidNotReceive().Save(Arg.Any<HomeWidgetSnapshot>());
    }

    [TestMethod]
    public void NextEvent_SkipsEndedEventsAndPicksTheFirstStart()
    {
        var now = Now.UtcDateTime;
        var running = Event("Bezig", 0, hours: 2);
        var ended = Event("Voorbij", -1);

        var next = HomeWidgetUpdater.NextEvent([Event("Later", 5), ended, running], now);

        next!.Title.Should().Be("Bezig");
    }

    [TestMethod]
    public void NextEvent_NoAcceptedEvent_IsNull() =>
        HomeWidgetUpdater.NextEvent([Event("Quiz", 2, EventResponse.Declined)], Now.UtcDateTime).Should().BeNull();
}
