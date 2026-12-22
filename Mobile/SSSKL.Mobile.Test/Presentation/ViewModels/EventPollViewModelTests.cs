using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class EventPollViewModelTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid PollId = Guid.NewGuid();
    private static readonly Guid First = Guid.NewGuid();
    private static readonly Guid Second = Guid.NewGuid();

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IHaptics _haptics = Substitute.For<IHaptics>();
    private readonly AppEndpoints _endpoints = new(new Uri("https://api.test"), new Uri("https://web.test"));

    private static EventPollItem Poll() => new()
    {
        Id = PollId, Title = "Kerstdiner", Description = "Waar en wanneer?", CreatorId = "creator", CreatorName = "Creator",
        Deadline = new DateTime(2026, 11, 20, 18, 0, 0, DateTimeKind.Utc), RespondentCount = 2,
        Options =
        [
            new EventPollOptionItem
            {
                Id = First, StartDateTime = new DateTime(2026, 12, 19, 18, 0, 0, DateTimeKind.Utc),
                EndDateTime = new DateTime(2026, 12, 19, 21, 0, 0, DateTimeKind.Utc),
                YesCount = 2, YesUsers = [new EventMember("a", "Anna", null), new EventMember("b", "Bert", null)]
            },
            new EventPollOptionItem
            {
                Id = Second, StartDateTime = new DateTime(2026, 12, 20, 18, 0, 0, DateTimeKind.Utc),
                NoCount = 1, NoUsers = [new EventMember("a", "Anna", null)], UserAnswer = EventPollAnswer.Maybe
            }
        ]
    };

    private EventPollDetailViewModel Detail()
    {
        var sut = new EventPollDetailViewModel(_api, _navigator, _dialogs, _haptics, NullLogger<EventPollDetailViewModel>.Instance);
        sut.Initialize(PollId);
        return sut;
    }

    [TestMethod]
    public async Task Detail_ShowsThePollAndItsDates()
    {
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>()).Returns(Poll());
        var sut = Detail();

        await sut.LoadAsync();

        sut.IsFound.Should().BeTrue();
        sut.Title.Should().Be("Kerstdiner");
        sut.HasDescription.Should().BeTrue();
        sut.StatusText.Should().Be(Texts.PollOpen);
        sut.DeadlineText.Should().Be(Texts.PollDeadline("20 nov 2026, 19:00"));
        sut.CanAnswer.Should().BeTrue();
        sut.ShowsManage.Should().BeFalse();
        sut.Options.Should().HaveCount(2);
        var first = sut.Options[0];
        first.DateText.Should().Be("za 19 dec 2026, 19:00 – 22:00");
        first.IsBest.Should().BeTrue();
        first.YesNamesText.Should().Be("Ja: Anna, Bert");
        first.HasMaybe.Should().BeFalse();
        sut.Options[1].IsMaybe.Should().BeTrue();
        sut.Options[1].IsBest.Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_NotFound()
    {
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(HttpStatusCode.NotFound, "Not Found"));
        var sut = Detail();

        await sut.LoadAsync();

        sut.IsNotFound.Should().BeTrue();
        sut.IsFound.Should().BeFalse();
    }

    [TestMethod]
    public async Task Answer_SendsIt_AndShowsTheNewCounts()
    {
        var answered = Poll() with
        {
            Options = [Poll().Options[0] with { YesCount = 3, UserAnswer = EventPollAnswer.Yes }, Poll().Options[1]]
        };
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>()).Returns(Poll());
        _api.AnswerEventPollAsync(PollId, First, EventPollAnswer.Yes, Arg.Any<CancellationToken>()).Returns(answered);
        var sut = Detail();
        await sut.LoadAsync();

        await sut.Options[0].AnswerCommand.ExecuteAsync(EventPollAnswer.Yes);

        await _api.Received(1).AnswerEventPollAsync(PollId, First, EventPollAnswer.Yes, Arg.Any<CancellationToken>());
        sut.Options[0].IsYes.Should().BeTrue();
        sut.Options[0].CountsText.Should().Be(Texts.PollCounts(3, 0, 0));
        _haptics.Received(1).Selection();
    }

    [TestMethod]
    public async Task Answer_Fails_RestoresTheOldAnswer()
    {
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>()).Returns(Poll());
        _api.AnswerEventPollAsync(PollId, Second, EventPollAnswer.No, Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = Detail();
        await sut.LoadAsync();
        var row = sut.Options[1];

        await row.AnswerCommand.ExecuteAsync(EventPollAnswer.No);

        row.UserAnswer.Should().Be(EventPollAnswer.Maybe);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.PollAnswerFailed);
    }

    [TestMethod]
    public async Task ClosedPoll_CannotBeAnswered_AndTheCreatorPlansTheEvent()
    {
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>())
            .Returns(Poll() with { IsClosed = true, VotingClosed = true, ChosenOptionId = Second, CanManage = true });
        var sut = Detail();

        await sut.LoadAsync();

        sut.CanAnswer.Should().BeFalse();
        sut.Options.Should().OnlyContain(o => !o.CanAnswer);
        sut.Options[1].IsChosen.Should().BeTrue();
        sut.Options.Should().OnlyContain(o => !o.IsBest);
        sut.CanClose.Should().BeFalse();
        sut.CanCreateEvent.Should().BeTrue();
        sut.StatusText.Should().Be(Texts.PollClosed);

        await sut.CreateEventCommand.ExecuteAsync(null);
        await _navigator.Received(1).OpenAsync($"events/new?pollId={PollId}");
    }

    [TestMethod]
    public async Task PollWithEvent_ShowsIt()
    {
        var eventId = Guid.NewGuid();
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>())
            .Returns(Poll() with { IsClosed = true, VotingClosed = true, ChosenOptionId = First, CanManage = true, EventId = eventId });
        var sut = Detail();
        await sut.LoadAsync();

        sut.HasEvent.Should().BeTrue();
        sut.CanCreateEvent.Should().BeFalse();
        sut.StatusText.Should().Be(Texts.PollEventCreated);
        await sut.OpenEventCommand.ExecuteAsync(null);
        await _navigator.Received(1).OpenAsync($"events/{eventId}");
    }

    [TestMethod]
    public async Task Close_AsksForTheDate_AndClosesOnIt()
    {
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>()).Returns(Poll() with { CanManage = true });
        _api.CloseEventPollAsync(PollId, Second, Arg.Any<CancellationToken>())
            .Returns(Poll() with { CanManage = true, IsClosed = true, VotingClosed = true, ChosenOptionId = Second });
        var sut = Detail();
        await sut.LoadAsync();
        sut.CanClose.Should().BeTrue();
        _dialogs.ActionSheetAsync(Texts.PollCloseTitle, Texts.Cancel, null, Arg.Any<string[]>()).Returns(sut.Options[1].DateText);

        await sut.CloseCommand.ExecuteAsync(null);

        await _api.Received(1).CloseEventPollAsync(PollId, Second, Arg.Any<CancellationToken>());
        sut.CanCreateEvent.Should().BeTrue();
        await _dialogs.Received(1).ToastAsync(Texts.PollClosedToast);
    }

    [TestMethod]
    public async Task Close_Cancelled_DoesNothing()
    {
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>()).Returns(Poll() with { CanManage = true });
        var sut = Detail();
        await sut.LoadAsync();
        _dialogs.ActionSheetAsync(default, default!, default, default!).ReturnsForAnyArgs(Texts.Cancel);

        await sut.CloseCommand.ExecuteAsync(null);

        await _api.DidNotReceiveWithAnyArgs().CloseEventPollAsync(default, default, default);
    }

    [TestMethod]
    public async Task EditOpensTheSpaForm_DeleteAsksFirst()
    {
        _api.GetEventPollAsync(PollId, Arg.Any<CancellationToken>()).Returns(Poll() with { CanManage = true });
        _dialogs.ConfirmAsync(Texts.DeletePoll, Texts.ConfirmDeletePoll, Texts.Delete, Texts.Cancel).Returns(true);
        var sut = Detail();
        await sut.LoadAsync();

        await sut.EditCommand.ExecuteAsync(null);
        await sut.DeleteCommand.ExecuteAsync(null);

        await _navigator.Received(1).OpenWebAsync($"events/polls/{PollId}/edit");
        await _api.Received(1).DeleteEventPollAsync(PollId, Arg.Any<CancellationToken>());
        await _navigator.Received(1).CloseAsync();
    }

    [TestMethod]
    public void PollRow_SummarisesThePoll_AndListsOpenOrUnplannedPolls()
    {
        var open = EventPollRow.From(Poll());
        open.StatusText.Should().Be(Texts.PollNotAnswered);
        open.NeedsAnswer.Should().BeTrue();
        open.DetailText.Should().Be(Texts.PollDeadline("20 nov 2026, 19:00"));

        EventPollRow.From(Poll() with { HasAnswered = true }).StatusText.Should().Be(Texts.PollAnswered);
        EventPollRow.From(Poll() with { IsClosed = true, VotingClosed = true }).DetailText.Should().Be(Texts.PollRespondents(2));

        EventPollRow.IsListed(Poll()).Should().BeTrue();
        EventPollRow.IsListed(Poll() with { IsClosed = true, CanManage = true }).Should().BeTrue();
        EventPollRow.IsListed(Poll() with { IsClosed = true, CanManage = true, EventId = Guid.NewGuid() }).Should().BeFalse();
        EventPollRow.IsListed(Poll() with { IsClosed = true }).Should().BeFalse();
    }

    [TestMethod]
    public void OptionDate_OnAnotherDay_ShowsTheEndsDate()
    {
        EventPollOptionRow.DateTextOf(new DateTime(2026, 12, 19, 18, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc))
            .Should().Be("za 19 dec 2026, 19:00 – zo 20 dec, 11:00");
        EventPollOptionRow.DateTextOf(new DateTime(2026, 12, 19, 18, 0, 0, DateTimeKind.Utc), null)
            .Should().Be("za 19 dec 2026, 19:00");
    }

    [TestMethod]
    public async Task Events_ListsThePolls_ForMembers()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik", Roles = [RoleNames.User] });
        var currentUser = new CurrentUserService(_api);
        await currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new Page<EventItem> { Items = [], TotalCount = 0 });
        _api.GetEventPollsAsync(0, EventsViewModel.PollCount, Arg.Any<CancellationToken>())
            .Returns(new Page<EventPollItem> { Items = [Poll(), Poll() with { Id = Guid.NewGuid(), IsClosed = true }], TotalCount = 2 });
        var sut = new EventsViewModel(_api, currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now),
            Substitute.For<IExternalLauncher>(), Substitute.For<IShareService>(), NullLogger<EventsViewModel>.Instance);

        await sut.LoadCommand.ExecuteAsync(null);

        sut.ShowsPolls.Should().BeTrue();
        sut.HasPolls.Should().BeTrue();
        sut.ShowsPollsSection.Should().BeTrue();
        sut.Polls.Should().ContainSingle().Which.Id.Should().Be(PollId);
        await sut.OpenPollCommand.ExecuteAsync(sut.Polls[0]);
        await _navigator.Received(1).OpenAsync($"events/polls/{PollId}");
        await sut.NewPollCommand.ExecuteAsync(null);
        await _navigator.Received(1).OpenWebAsync("events/polls/new");
    }

    [TestMethod]
    public async Task Events_NoPolls_HidesThePollsSection_ButKeepsNewPoll()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik", Roles = [RoleNames.User] });
        var currentUser = new CurrentUserService(_api);
        await currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new Page<EventItem> { Items = [], TotalCount = 0 });
        var polls = new Page<EventPollItem> { Items = [], TotalCount = 0 };
        _api.GetEventPollsAsync(0, EventsViewModel.PollCount, Arg.Any<CancellationToken>()).Returns(_ => polls);
        var sut = new EventsViewModel(_api, currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now),
            Substitute.For<IExternalLauncher>(), Substitute.For<IShareService>(), NullLogger<EventsViewModel>.Instance);
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await sut.LoadCommand.ExecuteAsync(null);

        // The toolbar's new-poll item follows ShowsPolls; the section only shows with polls in it.
        sut.ShowsPolls.Should().BeTrue();
        sut.ShowsPollsSection.Should().BeFalse();

        polls = new Page<EventPollItem> { Items = [Poll()], TotalCount = 1 };
        changed.Clear();
        await sut.LoadCommand.ExecuteAsync(null);

        sut.ShowsPollsSection.Should().BeTrue();
        changed.Should().Contain(nameof(EventsViewModel.ShowsPollsSection));
    }

    [TestMethod]
    public async Task Events_FeatureDisabled404_ShowsTheErrorState()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik", Roles = [RoleNames.User] });
        var currentUser = new CurrentUserService(_api);
        await currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(System.Net.HttpStatusCode.NotFound, "Resource not found", "feature_disabled"));
        var sut = new EventsViewModel(_api, currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now),
            Substitute.For<IExternalLauncher>(), Substitute.For<IShareService>(), NullLogger<EventsViewModel>.Instance);

        await sut.LoadAsync();

        sut.HasLoadError.Should().BeTrue();
    }

    [TestMethod]
    public async Task Events_PollsFail_EventsStillShow()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik", Roles = [RoleNames.User] });
        var currentUser = new CurrentUserService(_api);
        await currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new Page<EventItem> { Items = [new EventItem { Id = Guid.NewGuid(), Title = "Kamp" }], TotalCount = 1 });
        _api.GetEventPollsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = new EventsViewModel(_api, currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now),
            Substitute.For<IExternalLauncher>(), Substitute.For<IShareService>(), NullLogger<EventsViewModel>.Instance);

        await sut.LoadCommand.ExecuteAsync(null);

        sut.Items.Should().ContainSingle();
        sut.HasPolls.Should().BeFalse();
        sut.HasLoadError.Should().BeFalse();
    }

    [TestMethod]
    public async Task Events_PollsSwitchedOff_NoPollsSection()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser
        {
            Id = "me", FullName = "Ik", Roles = [RoleNames.User], DisabledFeatures = [AppFeatures.EventPolls],
        });
        var currentUser = new CurrentUserService(_api);
        await currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new Page<EventItem> { Items = [], TotalCount = 0 });
        var sut = new EventsViewModel(_api, currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now),
            Substitute.For<IExternalLauncher>(), Substitute.For<IShareService>(), NullLogger<EventsViewModel>.Instance);

        await sut.LoadCommand.ExecuteAsync(null);

        sut.ShowsPolls.Should().BeFalse();
        await _api.DidNotReceive().GetEventPollsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        currentUser.ShowsEvents.Should().BeTrue();
        currentUser.IsFeatureEnabled(AppFeatures.EventPolls).Should().BeFalse();
    }
}
