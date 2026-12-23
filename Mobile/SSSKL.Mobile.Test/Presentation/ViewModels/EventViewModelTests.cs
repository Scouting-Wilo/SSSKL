using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute.ExceptionExtensions;
using NSubstitute;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class EventViewModelTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid EventId = Guid.NewGuid();

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IPhotoPicker _photoPicker = Substitute.For<IPhotoPicker>();
    private readonly IShareService _share = Substitute.For<IShareService>();
    private readonly IExternalLauncher _launcher = Substitute.For<IExternalLauncher>();
    private readonly IMapsApp _maps = Substitute.For<IMapsApp>();
    private readonly IHomeWidget _homeWidget = Substitute.For<IHomeWidget>();
    private readonly AppEndpoints _endpoints = new(new Uri("https://api.test"), new Uri("https://web.test"));
    private CurrentUserService _currentUser = null!;

    private void SignIn(string id = "me", params string[] roles)
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = id, FullName = "Ik", Roles = roles.Length == 0 ? [RoleNames.User] : roles });
        _api.GetReactionsAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        _currentUser = new CurrentUserService(_api);
    }

    private static EventItem Event(Action<EventItem>? _ = null) => new()
    {
        Id = EventId, Title = "Kamp", Description = "<p>Leuk</p>", CreatorId = "creator",
        StartDateTime = new DateTime(2026, 11, 18, 19, 0, 0), EndDateTime = new DateTime(2026, 11, 18, 22, 0, 0),
        AcceptedUsers = [new EventMember("a", "anna", null), new EventMember("b", "bert", null), new EventMember("c", "cas", null), new EventMember("d", "dirk", null)],
        DeclinedUsers = [new EventMember("me", "ik", null)],
        UserResponse = EventResponse.Declined, LocationName = "Clubhuis", Latitude = 521234, Longitude = 5.1
    };

    private EventDetailViewModel Detail()
    {
        _api.GetBringListAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventBringList());
        var comments = new CommentsViewModel(_api, _currentUser, _navigator, _dialogs, _endpoints, NullLogger<CommentsViewModel>.Instance);
        var sut = new EventDetailViewModel(_api, _currentUser, _navigator, _dialogs, _photoPicker, _share, _launcher, _maps, _endpoints,
            new FakeTimeProvider(Now), comments,
            new HomeWidgetUpdater(_api, _currentUser ?? new CurrentUserService(_api), _homeWidget, new FakeTimeProvider(Now), NullLogger<HomeWidgetUpdater>.Instance),
            NullLogger<EventDetailViewModel>.Instance);
        sut.Initialize(EventId);
        return sut;
    }

    [TestMethod]
    public void EventRow_SummarisesTheCard()
    {
        // Act
        var row = EventRow.From(Event() with { EndDateTime = new DateTime(2026, 11, 1) }, Now.UtcDateTime, _endpoints);

        // Assert
        row.DateText.Should().Be("18 nov 2026, 20:00");
        row.IsPast.Should().BeTrue();
        row.IsDeclined.Should().BeTrue();
        row.Attendees.Should().HaveCount(EventRow.AvatarCount);
        row.MoreAttendeesText.Should().Be("+1");
        row.AttendeesText.Should().Be(Texts.AttendeeCount(4));
        row.AccessibleText.Should().Contain(Texts.Past).And.Contain(Texts.NotAttending);
    }

    [TestMethod]
    public async Task Events_FutureOnlyByDefault_AndSwitchingReloads()
    {
        // Arrange
        SignIn();
        _api.GetEventsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new Page<EventItem> { Items = [Event()], TotalCount = 1 });
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        var sut = new EventsViewModel(_api, _currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now), _launcher, _share, NullLogger<EventsViewModel>.Instance);

        // Act
        await sut.LoadCommand.ExecuteAsync(null);
        await sut.SetFutureOnlyCommand.ExecuteAsync(false);

        // Assert
        await _api.Received(1).GetEventsAsync(Arg.Is(0), Arg.Any<int>(), Arg.Is(true), Arg.Any<CancellationToken>());
        await _api.Received(1).GetEventsAsync(Arg.Is(0), Arg.Any<int>(), Arg.Is(false), Arg.Any<CancellationToken>());
        sut.ShowsAll.Should().BeTrue();
        sut.CanCreate.Should().BeTrue();

        await sut.NewEventCommand.ExecuteAsync(null);
        await _navigator.Received(1).OpenAsync("events/new");
    }

    [TestMethod]
    public async Task Detail_ShowsTheEvent()
    {
        // Arrange
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { RequiredRoles = ["Leiding"] });
        var sut = Detail();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.Title.Should().Be("Kamp");
        sut.StartText.Should().Be("woensdag 18 november 2026, 20:00");
        sut.IsDeclined.Should().BeTrue();
        sut.Accepted.Select(m => m.Name).Should().Equal("anna", "bert", "cas", "dirk");
        sut.Declined.Should().ContainSingle().Which.IsSelf.Should().BeTrue();
        sut.RequiredRolesText.Should().Be("Leiding");
        sut.CanRsvp.Should().BeFalse("you don't have the Leiding role");
        sut.ShowsRsvpNoRole.Should().BeTrue();
        sut.CanEdit.Should().BeFalse("someone else created it");
        sut.IsFound.Should().BeTrue();
    }

    [TestMethod]
    public void MapsUrl_ScalesMangledCoordinatesBackLikeTheSpa() =>
        EventDetailViewModel.MapsUrl(Event())!.ToString().Should().Be("https://www.google.com/maps/search/?api=1&query=52.1234,5.1");

    [TestMethod]
    public void PlaceOf_NeedsValidCoordinates()
    {
        EventDetailViewModel.PlaceOf(Event() with { Longitude = null }).Should().BeNull();
        EventDetailViewModel.PlaceOf(Event() with { Latitude = 95 }).Should().BeNull("latitudes stop at 90");
        EventDetailViewModel.PlaceOf(Event() with { LocationName = " " }).Should().Be(new MapPlace(52.1234, 5.1, null));
    }

    [TestMethod]
    public void DirectionsUrl_WithoutALocation_IsNull() =>
        EventDetailViewModel.DirectionsUrl(Event() with { Latitude = null, LocationName = null }).Should().BeNull();

    [TestMethod]
    public void MapsUrl_WithoutCoordinates_SearchesTheName() =>
        EventDetailViewModel.MapsUrl(Event() with { Latitude = null, LocationName = "Het Clubhuis" })!.AbsoluteUri.Should()
            .Be("https://www.google.com/maps/search/?api=1&query=Het%20Clubhuis");

    [TestMethod]
    public async Task Rsvp_SendsAndShowsTheNewState()
    {
        // Arrange
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _api.AnswerEventAsync(EventId, EventAnswer.Yes, null, Arg.Any<CancellationToken>())
            .Returns(Event() with { UserResponse = EventResponse.Accepted, UserAnswer = EventAnswer.Yes });
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.CanRsvp.Should().BeTrue();
        _api.ClearReceivedCalls();

        // Act
        await sut.RsvpCommand.ExecuteAsync(EventResponse.Accepted);

        // Assert
        await _api.Received(1).AnswerEventAsync(EventId, EventAnswer.Yes, null, Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync(Texts.RsvpAccepted);
        sut.IsAccepted.Should().BeTrue();
        // The home-screen widget looks up your next event again.
        await _api.Received().GetEventsAsync(0, HomeWidgetUpdater.EventsToScan, true, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Kiosk_CannotRsvp()
    {
        // Arrange: the API only lets members (User, Admin) respond.
        SignIn("me", RoleNames.Kiosk);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.CanRsvp.Should().BeFalse();
    }

    [TestMethod]
    public async Task Creator_CanEditAndDelete()
    {
        // Arrange
        SignIn("creator");
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.CanEdit.Should().BeTrue();
        sut.CanDelete.Should().BeTrue();

        // Act
        await sut.EditCommand.ExecuteAsync(null);
        await sut.DeleteCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(1).OpenAsync($"events/{EventId}/edit");
        await _api.Received(1).DeleteEventAsync(EventId, Arg.Any<CancellationToken>());
        await _navigator.Received(1).CloseAsync();
    }

    [TestMethod]
    public async Task CoOrganiser_CanEditButNotDelete()
    {
        // Arrange
        SignIn("co");
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with
        {
            Organisers = [new EventMember("creator", "Creator", null), new EventMember("co", "Co", "/pic/co")]
        });
        var sut = Detail();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.CanEdit.Should().BeTrue();
        sut.CanDelete.Should().BeFalse();
        sut.Organisers.Select(o => o.UserId).Should().Equal("creator", "co");
        sut.Organisers[1].IsSelf.Should().BeTrue();
    }

    [TestMethod]
    public async Task Organisers_FallBackToTheCreator()
    {
        // Arrange
        SignIn("someone");
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { CreatorName = "Creator" });
        var sut = Detail();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.Organisers.Should().ContainSingle().Which.UserId.Should().Be("creator");
        sut.CanEdit.Should().BeFalse();
        sut.CanDelete.Should().BeFalse();
    }

    [TestMethod]
    public async Task ChangeImage_UploadsThePickedPhoto()
    {
        // Arrange
        SignIn("creator");
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { ImageUrl = "/img/e.png" });
        _photoPicker.PickAsync().Returns(new PickedPhoto("kamp.jpg", "image/jpeg", [1, 2, 3]));
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.ChangeImageCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).UpdateEventImageAsync(EventId, new Base64FileUpload("kamp.jpg", "image/jpeg", "AQID"), Arg.Any<CancellationToken>());
        sut.ImageUrl.Should().StartWith("https://api.test/img/e.png?v=");
    }

    [TestMethod]
    public async Task ShareAndMaps_UseTheEvent()
    {
        // Arrange
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.ShareCommand.ExecuteAsync(null);

        // Assert
        await _share.Received(1).ShareAsync("Kamp", Texts.ShareEventText("Kamp"), new Uri($"https://web.test/share/events/{EventId}"));
    }

    [TestMethod]
    public async Task Maps_OpenThePlaceAndDirectionsInTheMapsApp()
    {
        // Arrange
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _maps.OpenAsync(Arg.Any<MapPlace>(), Arg.Any<bool>()).Returns(true);
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.OpenMapsCommand.ExecuteAsync(null);
        await sut.DirectionsCommand.ExecuteAsync(null);

        // Assert
        var place = new MapPlace(52.1234, 5.1, "Clubhuis");
        await _maps.Received(1).OpenAsync(place, false);
        await _maps.Received(1).OpenAsync(place, true);
        await _launcher.DidNotReceiveWithAnyArgs().OpenAsync(default!);
    }

    [TestMethod]
    public async Task Maps_WithoutAMapsApp_FallBackToGoogleMaps()
    {
        // Arrange
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _maps.OpenAsync(Arg.Any<MapPlace>(), Arg.Any<bool>()).Returns(false);
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.OpenMapsCommand.ExecuteAsync(null);
        await sut.DirectionsCommand.ExecuteAsync(null);

        // Assert
        await _launcher.Received(1).OpenAsync(new Uri("https://www.google.com/maps/search/?api=1&query=52.1234,5.1"));
        await _launcher.Received(1).OpenAsync(new Uri("https://www.google.com/maps/dir/?api=1&destination=52.1234%2C5.1"));
    }

    [TestMethod]
    public async Task Maps_WithOnlyAName_SearchGoogleMaps()
    {
        // Arrange
        SignIn();
        _maps.CanShowMap.Returns(true);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { Latitude = null, LocationName = "Het Clubhuis" });
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        await sut.DirectionsCommand.ExecuteAsync(null);

        // Assert
        sut.ShowsMap.Should().BeFalse();
        sut.CanOpenMaps.Should().BeTrue();
        await _maps.DidNotReceiveWithAnyArgs().OpenAsync(default!, default);
        await _launcher.Received(1).OpenAsync(new Uri("https://www.google.com/maps/dir/?api=1&destination=Het%20Clubhuis"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Map_ShowsThePlace_OnlyWhereThePhoneCanShowMaps(bool canShowMap)
    {
        // Arrange
        SignIn();
        _maps.CanShowMap.Returns(canShowMap);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.ShowsMap.Should().Be(canShowMap);
        sut.Place.Should().Be(canShowMap ? new MapPlace(52.1234, 5.1, "Clubhuis") : null);
        sut.MapDescription.Should().Be("Kaart van Clubhuis");
    }

    [TestMethod]
    public async Task Detail_Gone_IsNotFound()
    {
        // Arrange
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(HttpStatusCode.NotFound, "Not Found"));
        var sut = Detail();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.IsNotFound.Should().BeTrue();
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    public async Task Events_SubscribeCalendar_OffersTheCalendarApps()
    {
        _api.GetCalendarFeedAsync(Arg.Any<CancellationToken>()).Returns(new CalendarFeed("/api/v1/events/calendar/tok.ics"));
        var sut = new EventsViewModel(_api, _currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now), _launcher, _share, NullLogger<EventsViewModel>.Instance);

        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.CalendarOpenApp);
        await sut.SubscribeCalendarCommand.ExecuteAsync(null);
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.CalendarGoogle);
        await sut.SubscribeCalendarCommand.ExecuteAsync(null);
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.CalendarShareLink);
        await sut.SubscribeCalendarCommand.ExecuteAsync(null);
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(default(string));
        await sut.SubscribeCalendarCommand.ExecuteAsync(null);

        var feed = _endpoints.ResolveApiUrl("/api/v1/events/calendar/tok.ics")!;
        var webcal = "webcal" + feed[feed.IndexOf(':')..];
        await _launcher.Received(1).OpenAsync(new Uri(webcal));
        await _launcher.Received(1).OpenAsync(new Uri($"https://calendar.google.com/calendar/r?cid={Uri.EscapeDataString(webcal)}"));
        await _share.Received(1).ShareAsync(Texts.CalendarSubscribe, Texts.CalendarShareText, new Uri(feed));
    }

    [TestMethod]
    public async Task Events_SubscribeCalendar_ReportsALoadFailure()
    {
        _api.GetCalendarFeedAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = new EventsViewModel(_api, _currentUser, _navigator, _dialogs, _endpoints, new FakeTimeProvider(Now), _launcher, _share, NullLogger<EventsViewModel>.Instance);

        await sut.SubscribeCalendarCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.LoadFailed);
        await _dialogs.DidNotReceiveWithAnyArgs().ActionSheetAsync(default, default!, default, default!);
    }

    [TestMethod]
    public void CalendarLinks_KeepANonDefaultPort()
    {
        CalendarLinks.Webcal(new Uri("http://localhost:5251/api/x.ics")).ToString().Should().Be("webcal://localhost:5251/api/x.ics");
        CalendarLinks.Webcal(new Uri("https://api.example/api/x.ics")).ToString().Should().Be("webcal://api.example/api/x.ics");
    }

    [TestMethod]
    public async Task Detail_FullEvent_OnlyLetsYouDecline()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { UserResponse = null, MaxAttendees = 4, IsFull = true, ResponseDeadline = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc) });
        var sut = Detail();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.CapacityText.Should().Be(Texts.SpotsTaken(4, 4));
        sut.DeadlineText.Should().StartWith(Texts.RespondBefore("")).And.Contain("november");
        sut.RsvpCommand.CanExecute(EventResponse.Accepted).Should().BeFalse();
        sut.RsvpCommand.CanExecute(EventResponse.Declined).Should().BeTrue();
    }

    [TestMethod]
    public async Task Detail_ClosedResponses_LetYouChangeNothing()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { ResponseDeadline = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), ResponsesClosed = true });
        var sut = Detail();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.DeadlineText.Should().Be(Texts.ResponsesClosed);
        sut.HasCapacity.Should().BeFalse();
        sut.RsvpCommand.CanExecute(EventResponse.Accepted).Should().BeFalse();
        sut.RsvpCommand.CanExecute(EventResponse.Declined).Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_RsvpRefusedWithConflict_ExplainsAndReloads()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _api.AnswerEventAsync(EventId, EventAnswer.Yes, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(System.Net.HttpStatusCode.Conflict, "Conflict"));
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.RsvpCommand.ExecuteAsync(EventResponse.Accepted);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.RsvpNotPossible);
        await _api.Received(2).GetEventAsync(EventId, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Detail_AddToCalendar_OpensTheIcsFile()
    {
        var sut = Detail();

        await sut.AddToCalendarCommand.ExecuteAsync(null);

        await _launcher.Received(1).OpenAsync(new Uri(_endpoints.ResolveApiUrl($"/api/v1/Events/{EventId}/calendar")!));
    }

    [TestMethod]
    public async Task Detail_MaybeWithANote_ShowsTheAnswerAndTheMaybeList()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _api.AnswerEventAsync(EventId, EventAnswer.Maybe, "Kom later", Arg.Any<CancellationToken>()).Returns(Event() with
        {
            UserAnswer = EventAnswer.Maybe,
            UserNote = "Kom later",
            MaybeUsers = [new EventMember("me", "Ik", null) { Note = "Kom later" }],
        });
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.Note = " Kom later ";

        await sut.RsvpCommand.ExecuteAsync(EventAnswer.Maybe);

        sut.IsMaybe.Should().BeTrue();
        sut.NoteChanged.Should().BeFalse();
        sut.HasMaybe.Should().BeTrue();
        sut.Maybe.Should().ContainSingle(r => r.Subtitle == "Kom later");
        await _dialogs.Received(1).ToastAsync(Texts.RsvpMaybe);
    }

    [TestMethod]
    public async Task Detail_OlderApiWithoutUserAnswer_ReadsTheV1Response()
    {
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { UserResponse = EventResponse.Declined });
        var sut = Detail();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.IsDeclined.Should().BeTrue();
    }

    [TestMethod]
    public async Task Detail_BringList_ClaimsAnOpenItem()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var itemId = Guid.NewGuid();
        var sut = Detail();
        _api.GetBringListAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventBringList
        {
            Items = [new EventBringItem { Id = itemId, Name = "Chips" }, new EventBringItem { Id = Guid.NewGuid(), Name = "Bier", ClaimedBy = new EventMember("anna", "Anna", null) }],
        });
        _api.ClaimBringItemAsync(EventId, itemId, true, Arg.Any<CancellationToken>())
            .Returns(new EventBringItem { Id = itemId, Name = "Chips", ClaimedBy = new EventMember("me", "Ik", null) });

        await sut.LoadCommand.ExecuteAsync(null);
        sut.ShowsBringList.Should().BeTrue();
        sut.BringItems[0].ActionText.Should().Be(Texts.BringListClaim);
        sut.BringItems[1].Status.Should().Be(Texts.BringListBy("Anna"));
        sut.BringItems[1].HasAction.Should().BeFalse();

        await sut.ToggleBringItemCommand.ExecuteAsync(sut.BringItems[0]);

        sut.BringItems[0].IsMine.Should().BeTrue();
        sut.BringItems[0].ActionText.Should().Be(Texts.BringListUnclaim);
    }

    private static EventPhoto Photo(Guid id, bool canDelete = false) => new()
    {
        Id = id, ImageUrl = $"/api/v1/blob/event/photo/{id}", ThumbnailUrl = $"/api/v1/blob/event/photo/{id}/thumbnail",
        UploadedById = "anna", UploadedByName = "Anna", CreatedOn = new DateTime(2026, 11, 10, 19, 30, 0, DateTimeKind.Utc), CanDelete = canDelete,
    };

    [TestMethod]
    public async Task Detail_Photos_ShowTheGridWithResolvedUrlsAndTheCount()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var id = Guid.NewGuid();
        var sut = Detail();
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventPhotoList { Items = [Photo(id)], CanUpload = true, MaxPhotos = 100 });

        await sut.LoadCommand.ExecuteAsync(null);

        sut.ShowsPhotos.Should().BeTrue();
        sut.ShowsPhotosHint.Should().BeFalse();
        sut.PhotoCountText.Should().Be(Texts.EventPhotosCount(1, 100));
        sut.Photos[0].ThumbnailUrl.Should().Be($"https://api.test/api/v1/blob/event/photo/{id}/thumbnail");
        sut.Photos[0].AltText.Should().Be(Texts.EventPhotoAlt("Anna"));
        sut.Photos[0].Caption.Should().StartWith("Door Anna · Gisteren");
        sut.AddPhotoCommand.CanExecute(null).Should().BeTrue();
    }

    [TestMethod]
    public async Task Detail_Photos_HiddenWithoutPhotosForSomeoneWhoCannotAdd()
    {
        SignIn("kiosk", RoleNames.Kiosk);
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventPhotoList { MaxPhotos = 100 });

        await sut.LoadCommand.ExecuteAsync(null);

        sut.ShowsPhotos.Should().BeFalse();
        sut.AddPhotoCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_Photos_AddsAPickedPhotoUntilTheEventIsFull()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventPhotoList { CanUpload = true, MaxPhotos = 1 });
        _photoPicker.PickAsync().Returns(new PickedPhoto("kamp.jpg", "image/jpeg", [1, 2, 3]));
        var added = Guid.NewGuid();
        _api.AddEventPhotoAsync(EventId, Arg.Any<Base64FileUpload>(), Arg.Any<CancellationToken>()).Returns(Photo(added, canDelete: true));

        await sut.LoadCommand.ExecuteAsync(null);
        sut.ShowsPhotosHint.Should().BeTrue();
        await sut.AddPhotoCommand.ExecuteAsync(null);

        await _api.Received(1).AddEventPhotoAsync(EventId, Arg.Is<Base64FileUpload>(u => u.FileName == "kamp.jpg" && u.Base64Content == "AQID"), Arg.Any<CancellationToken>());
        sut.Photos.Should().ContainSingle(p => p.Id == added);
        sut.PhotosFull.Should().BeTrue();
        sut.AddPhotoCommand.CanExecute(null).Should().BeFalse();
        await _dialogs.Received(1).ToastAsync(Texts.EventPhotoAdded);
    }

    [TestMethod]
    public async Task Detail_Photos_RefusesTooLargeFilesAndShowsTheApiReason()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventPhotoList { CanUpload = true, MaxPhotos = 100 });
        await sut.LoadCommand.ExecuteAsync(null);

        _photoPicker.PickAsync().Returns(new PickedPhoto("groot.jpg", "image/jpeg", new byte[EventDetailViewModel.MaxPhotoBytes + 1]));
        await sut.AddPhotoCommand.ExecuteAsync(null);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.EventPhotoTooLarge);

        _photoPicker.PickAsync().Returns(new PickedPhoto("kamp.jpg", "image/jpeg", [1]));
        _api.AddEventPhotoAsync(EventId, Arg.Any<Base64FileUpload>(), Arg.Any<CancellationToken>())
            .Returns<EventPhoto>(_ => throw new ApiException(HttpStatusCode.Conflict, "Dit evenement heeft al 100 foto's."));
        await sut.AddPhotoCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, "Dit evenement heeft al 100 foto's.");
        sut.Photos.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Detail_Photos_TapViewsOrDeletesAfterConfirming()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var id = Guid.NewGuid();
        var sut = Detail();
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventPhotoList { Items = [Photo(id, canDelete: true)], CanUpload = true, MaxPhotos = 100 });
        await sut.LoadCommand.ExecuteAsync(null);

        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.EventPhotoView);
        await sut.OpenPhotoCommand.ExecuteAsync(sut.Photos[0]);
        await _launcher.Received(1).OpenAsync(new Uri($"https://api.test/api/v1/blob/event/photo/{id}"));

        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.EventPhotoDelete);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        await sut.OpenPhotoCommand.ExecuteAsync(sut.Photos[0]);

        await _api.Received(1).DeleteEventPhotoAsync(EventId, id, Arg.Any<CancellationToken>());
        sut.Photos.Should().BeEmpty();
        sut.ShowsPhotosHint.Should().BeTrue();
    }

    [TestMethod]
    public async Task Detail_Photos_FailuresKeepThePageWorking()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var id = Guid.NewGuid();
        var sut = Detail();
        // An older API without photos: the page loads without them.
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>()).Returns<EventPhotoList>(_ => throw new ApiException(HttpStatusCode.NotFound, "Not found"));
        await sut.LoadCommand.ExecuteAsync(null);
        sut.ShowsPhotos.Should().BeFalse();

        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventPhotoList { Items = [Photo(id, canDelete: true)], CanUpload = true, MaxPhotos = 100 });
        await sut.LoadCommand.ExecuteAsync(null);

        // Cancelled, failed or empty picks add nothing.
        _photoPicker.PickAsync().Returns(Task.FromException<PickedPhoto?>(new OperationCanceledException()));
        await sut.AddPhotoCommand.ExecuteAsync(null);
        _photoPicker.PickAsync().Returns(Task.FromException<PickedPhoto?>(new InvalidOperationException("No permission")));
        await sut.AddPhotoCommand.ExecuteAsync(null);
        _photoPicker.PickAsync().Returns(Task.FromResult<PickedPhoto?>(null));
        await sut.AddPhotoCommand.ExecuteAsync(null);
        _photoPicker.PickAsync().Returns(new PickedPhoto("kamp.jpg", "image/jpeg", [1]));
        _api.AddEventPhotoAsync(EventId, Arg.Any<Base64FileUpload>(), Arg.Any<CancellationToken>())
            .Returns<EventPhoto>(_ => throw new HttpRequestException("offline"));
        await sut.AddPhotoCommand.ExecuteAsync(null);

        await _dialogs.Received(2).AlertAsync(Texts.Error, Texts.EventPhotoFailed);
        sut.Photos.Should().ContainSingle();
        sut.IsUploadingPhoto.Should().BeFalse();

        // Declining the confirmation keeps the photo; a failed delete says so; one already gone drops off.
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.EventPhotoDelete);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(false);
        await sut.OpenPhotoCommand.ExecuteAsync(sut.Photos[0]);
        await _api.DidNotReceiveWithAnyArgs().DeleteEventPhotoAsync(default, default, default);

        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
        _api.DeleteEventPhotoAsync(EventId, id, Arg.Any<CancellationToken>()).Returns(Task.FromException(new HttpRequestException("offline")));
        await sut.OpenPhotoCommand.ExecuteAsync(sut.Photos[0]);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.EventPhotoDeleteFailed);
        sut.Photos.Should().ContainSingle();

        _api.DeleteEventPhotoAsync(EventId, id, Arg.Any<CancellationToken>()).Returns(Task.FromException(new ApiException(HttpStatusCode.NotFound, "Not found")));
        await sut.OpenPhotoCommand.ExecuteAsync(sut.Photos[0]);
        sut.Photos.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Detail_BringList_OrganisersAddItems()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();
        _api.GetBringListAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventBringList { CanManage = true });
        _api.AddBringItemAsync(EventId, "Stokken", Arg.Any<CancellationToken>()).Returns(new EventBringItem { Id = Guid.NewGuid(), Name = "Stokken" });

        await sut.LoadCommand.ExecuteAsync(null);
        sut.ShowsBringListHint.Should().BeTrue();
        sut.NewBringItem = " Stokken ";
        await sut.AddBringItemCommand.ExecuteAsync(null);

        sut.BringItems.Should().ContainSingle(i => i.Name == "Stokken" && i.CanRemove);
        sut.NewBringItem.Should().BeEmpty();
        sut.ShowsBringListHint.Should().BeFalse();
    }

    private async Task<EventDetailViewModel> LoadedWithBringListAsync(EventBringList list)
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();
        _api.GetBringListAsync(EventId, Arg.Any<CancellationToken>()).Returns(list);
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }

    [TestMethod]
    public async Task Detail_SaveNote_SendsTheCurrentAnswerWithTheNote()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { UserAnswer = EventAnswer.No });
        _api.AnswerEventAsync(EventId, EventAnswer.No, "Ziek", Arg.Any<CancellationToken>())
            .Returns(Event() with { UserAnswer = EventAnswer.No, UserNote = "Ziek" });
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.Note = "Ziek";

        await sut.SaveNoteCommand.ExecuteAsync(null);

        await _dialogs.Received(1).ToastAsync(Texts.AnswerNoteSaved);
    }

    [TestMethod]
    public async Task Detail_SaveNote_WithoutAnAnswer_SendsNothing()
    {
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { UserResponse = null, DeclinedUsers = [] });
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.SaveNoteCommand.ExecuteAsync(null);

        await _api.DidNotReceiveWithAnyArgs().AnswerEventAsync(default, default!, default);
    }

    [TestMethod]
    public async Task Detail_Rsvp_BadRequestShowsTheMessage_OtherFailuresAGenericOne()
    {
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _api.AnswerEventAsync(EventId, Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns<EventItem>(_ => throw new ApiException(HttpStatusCode.BadRequest, "Notitie te lang"), _ => throw new HttpRequestException("offline"));
        var sut = Detail();
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.RsvpCommand.ExecuteAsync(EventAnswer.Yes);
        await sut.RsvpCommand.ExecuteAsync(EventAnswer.Yes);

        await _dialogs.Received(1).AlertAsync(Texts.Error, "Notitie te lang");
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.RsvpFailed);
        sut.IsResponding.Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_BringList_FailsToLoad_PageStillWorks()
    {
        SignIn();
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Detail();
        _api.GetBringListAsync(EventId, Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(HttpStatusCode.NotFound, "Not Found"));

        await sut.LoadCommand.ExecuteAsync(null);

        sut.Title.Should().Be("Kamp");
        sut.BringItems.Should().BeEmpty();
        sut.CanManageBringList.Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_BringList_AddFailures_ShowTheReason()
    {
        var sut = await LoadedWithBringListAsync(new EventBringList { CanManage = true });
        _api.AddBringItemAsync(EventId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<EventBringItem>(_ => throw new ApiException(HttpStatusCode.Conflict, "Staat er al op"), _ => throw new HttpRequestException("offline"));

        sut.NewBringItem = "  ";
        await sut.AddBringItemCommand.ExecuteAsync(null);
        sut.NewBringItem = "Chips";
        await sut.AddBringItemCommand.ExecuteAsync(null);
        await sut.AddBringItemCommand.ExecuteAsync(null);

        await _api.Received(2).AddBringItemAsync(EventId, "Chips", Arg.Any<CancellationToken>());
        await _dialogs.Received(1).AlertAsync(Texts.Error, "Staat er al op");
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.BringListFailed);
        sut.NewBringItem.Should().Be("Chips");
    }

    [TestMethod]
    public async Task Detail_BringList_TakenMeanwhile_Reloads()
    {
        var itemId = Guid.NewGuid();
        var sut = await LoadedWithBringListAsync(new EventBringList { Items = [new EventBringItem { Id = itemId, Name = "Chips" }] });
        _api.ClaimBringItemAsync(EventId, itemId, true, Arg.Any<CancellationToken>())
            .Returns<EventBringItem>(_ => throw new ApiException(HttpStatusCode.Conflict, "Taken"), _ => throw new HttpRequestException("offline"));
        _api.GetBringListAsync(EventId, Arg.Any<CancellationToken>()).Returns(new EventBringList
        {
            Items = [new EventBringItem { Id = itemId, Name = "Chips", ClaimedBy = new EventMember("anna", "Anna", null) }],
        });

        await sut.ToggleBringItemCommand.ExecuteAsync(sut.BringItems[0]);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.BringListTaken);
        sut.BringItems[0].IsClaimed.Should().BeTrue();

        await sut.ToggleBringItemCommand.ExecuteAsync(new BringItemRow(itemId, "Chips", "", false, false, Texts.BringListClaim, false));
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.BringListFailed);
    }

    [TestMethod]
    public async Task Detail_BringList_OrganisersRemoveItems()
    {
        var keep = Guid.NewGuid();
        var drop = Guid.NewGuid();
        var sut = await LoadedWithBringListAsync(new EventBringList
        {
            CanManage = true,
            Items = [new EventBringItem { Id = drop, Name = "Stokken" }, new EventBringItem { Id = keep, Name = "Chips" }],
        });
        _api.DeleteBringItemAsync(EventId, keep, Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        sut.BringItems[0].RemoveText.Should().Contain("Stokken");

        await sut.RemoveBringItemCommand.ExecuteAsync(sut.BringItems[0]);
        await sut.RemoveBringItemCommand.ExecuteAsync(sut.BringItems[0]);

        sut.BringItems.Should().ContainSingle(i => i.Id == keep);
        sut.HasBringItems.Should().BeTrue();
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.BringListFailed);
    }

    [TestMethod]
    public async Task Detail_Photos_DownloadsTheZipIntoTheShareSheet()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { Title = "Kamp: zomer" });
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>())
            .Returns(new EventPhotoList { Items = [Photo(Guid.NewGuid()), Photo(Guid.NewGuid())], MaxPhotos = 100 });
        Func<Stream, Task>? writer = null;
        _share.ShareFileAsync(default!, default!, default!, default!).ReturnsForAnyArgs(ci =>
        {
            writer = ci.ArgAt<Func<Stream, Task>>(3);
            return Task.CompletedTask;
        });
        var sut = Detail();

        await sut.LoadCommand.ExecuteAsync(null);
        sut.CanDownloadPhotos.Should().BeTrue();
        await sut.DownloadPhotosCommand.ExecuteAsync(null);
        using var destination = new MemoryStream();
        await writer!(destination);

        await _share.Received(1).ShareFileAsync(Texts.EventPhotosDownload, "Kamp zomer - foto's.zip", "application/zip", Arg.Any<Func<Stream, Task>>());
        await _api.Received(1).DownloadEventPhotosAsync(EventId, destination, Arg.Any<CancellationToken>());
        sut.IsDownloadingPhotos.Should().BeFalse();
    }

    [TestMethod]
    public async Task Detail_Photos_DownloadNeedsTwoPhotos_AndAFailureAlerts()
    {
        SignIn();
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        _api.GetEventPhotosAsync(EventId, Arg.Any<CancellationToken>())
            .Returns(new EventPhotoList { Items = [Photo(Guid.NewGuid())], MaxPhotos = 100 });
        _share.ShareFileAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(Task.FromException(new HttpRequestException("offline")));
        var sut = Detail();

        await sut.LoadCommand.ExecuteAsync(null);
        sut.CanDownloadPhotos.Should().BeFalse();
        sut.DownloadPhotosCommand.CanExecute(null).Should().BeFalse();
        sut.Photos.Add(sut.Photos[0] with { Id = Guid.NewGuid() });
        await sut.DownloadPhotosCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.EventPhotosDownloadFailed);
        sut.IsDownloadingPhotos.Should().BeFalse();
    }

    [TestMethod]
    public void SafeFileName_DropsCharactersFileSystemsRefuse()
    {
        EventDetailViewModel.SafeFileName("  ..Bonte/avond?..  ").Should().Be("Bonte avond");
        EventDetailViewModel.SafeFileName(null).Should().BeEmpty();
        EventDetailViewModel.SafeFileName(new string('a', 80)).Should().HaveLength(60);
        Texts.EventPhotosArchiveName("").Should().Be("fotos.zip");
    }
}
