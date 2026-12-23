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
public class EventEditViewModelTests
{
    // 11 Nov 2026, 13:30 in Amsterdam (UTC+1).
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 30, 0, TimeSpan.Zero);
    private static readonly Guid EventId = Guid.NewGuid();
    private static readonly string[] NewRoles = ["Bevers"];
    private static readonly string[] NewOrganisers = ["me", "bert"];
    private static readonly string[] EditOrganisers = ["creator", "me", "bert"];
    private static readonly string[] EditRoles = ["Leiding", "Stam"];

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IMapsApp _maps = Substitute.For<IMapsApp>();
    private readonly AppEndpoints _endpoints = new(new Uri("https://api.test"), new Uri("https://web.test"));
    private readonly FakeTimeProvider _time = new(Now);

    [TestInitialize]
    public void Setup()
    {
        SignIn("me", RoleNames.User);
        _maps.CanShowMap.Returns(true);
        _api.GetRolesAsync(Arg.Any<CancellationToken>()).Returns([new RoleItem("1", "Leiding"), new RoleItem("2", "Bevers")]);
        _api.GetUsersAsync(0, 1000, Arg.Any<CancellationToken>()).Returns(new Page<UserSummary>
        {
            Items =
            [
                new UserSummary { Id = "me", FullName = "Ik" },
                new UserSummary { Id = "bert", FullName = "Bert", ProfilePictureUrl = "/pic/bert" },
                new UserSummary { Id = "anna", FullName = "Anna" },
                new UserSummary { Id = "annet", UserName = "annet" }
            ],
            TotalCount = 4
        });
    }

    private CurrentUserService _currentUser = null!;

    private void SignIn(string id, params string[] roles)
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = id, FullName = "Ik", Roles = roles });
        _currentUser = new CurrentUserService(_api);
    }

    private EventEditViewModel Sut(Guid? id = null)
    {
        var sut = new EventEditViewModel(_api, _currentUser, _navigator, _dialogs, _maps, _endpoints, _time, NullLogger<EventEditViewModel>.Instance);
        sut.Initialize(id);
        return sut;
    }

    private static EventItem Event() => new()
    {
        Id = EventId, Title = "Kamp", Description = "<p>Leuk</p><p><br></p><p>Neem een slaapzak mee</p>", CreatorId = "creator",
        StartDateTime = new DateTime(2026, 11, 18, 18, 0, 0, DateTimeKind.Utc), EndDateTime = new DateTime(2026, 11, 18, 21, 0, 0, DateTimeKind.Utc),
        ResponseDeadline = new DateTime(2026, 11, 17, 11, 0, 0, DateTimeKind.Utc), MaxAttendees = 20,
        LocationName = "Clubhuis", Latitude = 52.09, Longitude = 5.12,
        RequiredRoles = ["Leiding", "Stam"],
        Organisers = [new EventMember("creator", "Creator", null), new EventMember("me", "Ik", null), new EventMember("bert", "Bert", null)]
    };

    private async Task<EventEditViewModel> LoadedNewAsync()
    {
        var sut = Sut();
        await sut.LoadAsync();
        sut.Title = "Kamp";
        sut.Description = "Leuk";
        return sut;
    }

    [TestMethod]
    public async Task New_StartsTomorrowAtTheNextHour()
    {
        // Act
        var sut = await LoadedNewAsync();

        // Assert
        sut.IsNew.Should().BeTrue();
        sut.PageTitle.Should().Be(Texts.NewEvent);
        sut.StartDate.Should().Be(new DateTime(2026, 11, 12));
        sut.StartTime.Should().Be(TimeSpan.FromHours(14));
        sut.EndTime.Should().Be(TimeSpan.FromHours(15));
        sut.HasDeadline.Should().BeFalse();
        sut.Roles.Select(r => r.Name).Should().Equal("Leiding", "Bevers");
        sut.HasRoles.Should().BeTrue();
    }

    [TestMethod]
    public async Task Edit_FillsTheForm()
    {
        // Arrange
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Sut(EventId);

        // Act
        await sut.LoadAsync();

        // Assert
        sut.PageTitle.Should().Be(Texts.EditEvent);
        sut.Title.Should().Be("Kamp");
        sut.Description.Should().Be("Leuk\n\nNeem een slaapzak mee");
        sut.StartDate.Should().Be(new DateTime(2026, 11, 18));
        sut.StartTime.Should().Be(TimeSpan.FromHours(19));
        sut.EndTime.Should().Be(TimeSpan.FromHours(22));
        sut.HasDeadline.Should().BeTrue();
        sut.DeadlineDate.Should().Be(new DateTime(2026, 11, 17));
        sut.DeadlineTime.Should().Be(TimeSpan.FromHours(12));
        sut.MaxAttendees.Should().Be("20");
        sut.LocationName.Should().Be("Clubhuis");
        sut.Place.Should().Be(new MapPlace(52.09, 5.12, "Clubhuis"));
        sut.HasLocation.Should().BeTrue();
        sut.SearchesLocation.Should().BeFalse();
        // A role the list doesn't offer stays, so saving keeps it.
        sut.Roles.Where(r => r.IsSelected).Select(r => r.Name).Should().Equal("Leiding", "Stam");
        sut.Organisers.Select(o => o.UserId).Should().Equal("me", "bert");
        sut.Organisers[1].PictureUrl.Should().Be("https://api.test/pic/bert");
    }

    [TestMethod]
    public async Task Edit_NotAnOrganiser_IsRefused()
    {
        // Arrange
        SignIn("someone", RoleNames.User);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Sut(EventId);

        // Act
        await sut.LoadAsync();

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.EditEventNotAllowed);
        await _navigator.Received(1).CloseAsync();
        sut.HasLoaded.Should().BeFalse();
    }

    [TestMethod]
    public async Task Edit_AsAdmin_IsAllowed()
    {
        // Arrange
        SignIn("admin", RoleNames.Admin);
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Sut(EventId);

        // Act
        await sut.LoadAsync();

        // Assert
        sut.HasLoaded.Should().BeTrue();
    }

    [TestMethod]
    public async Task Load_Fails_ClosesTheForm()
    {
        // Arrange
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = Sut(EventId);

        // Act
        await sut.LoadAsync();

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.LoadFailed);
        await _navigator.Received(1).CloseAsync();
    }

    [TestMethod]
    public async Task Load_WithoutRolesOrMembers_StillWorks()
    {
        // Arrange
        _api.GetRolesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(HttpStatusCode.Forbidden, "no"));
        _api.GetUsersAsync(0, 1000, Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = Sut();

        // Act
        await sut.LoadAsync();

        // Assert
        sut.HasLoaded.Should().BeTrue();
        sut.HasRoles.Should().BeFalse();
    }

    [TestMethod]
    public async Task StartAfterEnd_MovesTheEnd()
    {
        // Arrange
        var sut = await LoadedNewAsync();

        // Act
        sut.StartTime = TimeSpan.FromHours(16);

        // Assert
        sut.EndTime.Should().Be(TimeSpan.FromHours(17));

        // Act: an earlier start keeps the end
        sut.StartTime = TimeSpan.FromHours(10);

        // Assert
        sut.EndTime.Should().Be(TimeSpan.FromHours(17));
    }

    [TestMethod]
    public async Task PlaceSearch_WaitsForTypingToStop()
    {
        // Arrange
        var place = new PlaceResult("Clubhuis", "Utrecht", 52.09, 5.12);
        _api.SearchPlacesAsync("Clubh", Arg.Any<CancellationToken>()).Returns([place]);
        var sut = await LoadedNewAsync();

        // Act
        sut.LocationQuery = "Cl";
        sut.LocationQuery = "Clu";
        sut.LocationQuery = "Clubh";
        _time.Advance(EventEditViewModel.SearchDelay);
        await WaitUntilAsync(() => sut.PlaceSuggestions.Count > 0);

        // Assert
        await _api.Received(1).SearchPlacesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        sut.PlaceSuggestions.Should().Equal(place);
        sut.IsSearchingPlaces.Should().BeFalse();
        sut.CanUseTypedLocation.Should().BeTrue();
        sut.UseTypedLocationText.Should().Be(Texts.UseTypedLocation("Clubh"));
    }

    [TestMethod]
    public async Task PlaceSearch_NothingFound_SaysSo()
    {
        // Arrange
        _api.SearchPlacesAsync("Nergens", Arg.Any<CancellationToken>()).Returns([]);
        var sut = await LoadedNewAsync();

        // Act
        sut.LocationQuery = "Nergens";
        _time.Advance(EventEditViewModel.SearchDelay);
        await WaitUntilAsync(() => sut.HasNoPlaces);

        // Assert
        sut.PlaceSuggestions.Should().BeEmpty();
    }

    [TestMethod]
    public async Task PlaceSearch_Fails_SaysNothingFound()
    {
        // Arrange
        _api.SearchPlacesAsync("Clubhuis", Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = await LoadedNewAsync();

        // Act
        sut.LocationQuery = "Clubhuis";
        _time.Advance(EventEditViewModel.SearchDelay);
        await WaitUntilAsync(() => sut.HasNoPlaces);

        // Assert
        sut.IsSearchingPlaces.Should().BeFalse();
    }

    [TestMethod]
    public async Task SelectPlace_SetsTheLocationAndMap()
    {
        // Arrange
        var sut = await LoadedNewAsync();
        sut.LocationQuery = "Clubhuis";

        // Act
        sut.SelectPlaceCommand.Execute(new PlaceResult("Clubhuis", "Utrecht", 52.09, 5.12));

        // Assert
        sut.LocationName.Should().Be("Clubhuis");
        sut.LocationAddress.Should().Be("Utrecht");
        sut.HasCoordinates.Should().BeTrue();
        sut.ShowsMap.Should().BeTrue();
        sut.LocationQuery.Should().BeEmpty();
        sut.SearchesLocation.Should().BeFalse();
    }

    [TestMethod]
    public async Task SelectPlace_PhoneWithoutMaps_ShowsNoMap()
    {
        // Arrange
        _maps.CanShowMap.Returns(false);
        var sut = await LoadedNewAsync();

        // Act
        sut.SelectPlaceCommand.Execute(new PlaceResult("Clubhuis", null, 52.09, 5.12));

        // Assert
        sut.HasCoordinates.Should().BeTrue();
        sut.ShowsMap.Should().BeFalse();
    }

    [TestMethod]
    public async Task UseTypedLocation_IsANameWithoutCoordinates()
    {
        // Arrange
        var sut = await LoadedNewAsync();
        sut.LocationQuery = "  Bij Anna thuis ";

        // Act
        sut.UseTypedLocationCommand.Execute(null);

        // Assert
        sut.LocationName.Should().Be("Bij Anna thuis");
        sut.HasCoordinates.Should().BeFalse();
        sut.HasLocation.Should().BeTrue();

        // Act
        sut.ClearLocationCommand.Execute(null);

        // Assert
        sut.HasLocation.Should().BeFalse();
        sut.SearchesLocation.Should().BeTrue();
    }

    [TestMethod]
    public async Task UseTypedLocation_Empty_DoesNothing()
    {
        // Arrange
        var sut = await LoadedNewAsync();

        // Act
        sut.UseTypedLocationCommand.Execute(null);

        // Assert
        sut.HasLocation.Should().BeFalse();
    }

    [TestMethod]
    public async Task OrganiserSearch_ListsOtherMembers()
    {
        // Arrange
        var sut = await LoadedNewAsync();

        // Act
        sut.OrganiserQuery = "an";

        // Assert: not yourself (the creator), sorted by name
        sut.OrganiserMatches.Select(m => m.UserId).Should().Equal("anna", "annet");

        // Act
        sut.AddOrganiserCommand.Execute(sut.OrganiserMatches[0]);
        sut.OrganiserQuery = "an";

        // Assert
        sut.Organisers.Select(o => o.UserId).Should().Equal("anna");
        sut.HasOrganisers.Should().BeTrue();
        sut.OrganiserMatches.Select(m => m.UserId).Should().Equal("annet");

        // Act
        sut.RemoveOrganiserCommand.Execute(sut.Organisers[0]);
        sut.OrganiserQuery = "";

        // Assert
        sut.Organisers.Should().BeEmpty();
        sut.OrganiserMatches.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SaveNew_CreatesAndOpensTheEvent()
    {
        // Arrange
        var created = Guid.NewGuid();
        _api.CreateEventAsync(Arg.Any<EventSave>(), Arg.Any<CancellationToken>()).Returns(new EventItem { Id = created });
        var sut = await LoadedNewAsync();
        sut.Description = "Leuk\n\nNeem <eten> mee";
        sut.MaxAttendees = "12";
        sut.HasDeadline = true;
        sut.DeadlineDate = new DateTime(2026, 11, 12);
        sut.DeadlineTime = TimeSpan.FromHours(12);
        sut.SelectPlaceCommand.Execute(new PlaceResult("Clubhuis", null, 52.09, 5.12));
        sut.Roles[1].IsSelected = true;
        sut.AddOrganiserCommand.Execute(new OrganiserChoice("bert", "Bert", null));

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).CreateEventAsync(Arg.Is<EventSave>(s =>
            s.Title == "Kamp"
            && s.Description == "<p>Leuk</p><p><br></p><p>Neem &lt;eten&gt; mee</p>"
            && s.StartDateTime == new DateTime(2026, 11, 12, 13, 0, 0)
            && s.EndDateTime == new DateTime(2026, 11, 12, 14, 0, 0)
            && s.ResponseDeadline == new DateTime(2026, 11, 12, 11, 0, 0)
            && s.MaxAttendees == 12
            && s.LocationName == "Clubhuis" && s.Latitude == 52.09 && s.Longitude == 5.12
            && s.RequiredRoles.SequenceEqual(NewRoles)
            && s.OrganiserIds.SequenceEqual(NewOrganisers)), Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync(Texts.EventSaved);
        await _navigator.Received(1).CloseAsync();
        await _navigator.Received(1).OpenAsync($"events/{created}");
    }

    [TestMethod]
    public async Task SaveEdit_KeepsUnchangedFormattingAndCloses()
    {
        // Arrange
        var item = Event() with { Description = "<p><strong>Leuk</strong></p>" };
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(item);
        var sut = Sut(EventId);
        await sut.LoadAsync();

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).UpdateEventAsync(EventId, Arg.Is<EventSave>(s =>
            s.Description == "<p><strong>Leuk</strong></p>"
            && s.OrganiserIds.SequenceEqual(EditOrganisers)
            && s.RequiredRoles.SequenceEqual(EditRoles)), Arg.Any<CancellationToken>());
        await _dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!, default!, default!, default!);
        await _navigator.Received(1).CloseAsync();
    }

    [TestMethod]
    public async Task SaveEdit_ChangedFormattedDescription_AsksFirst()
    {
        // Arrange
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event() with { Description = "<p><strong>Leuk</strong></p>" });
        var sut = Sut(EventId);
        await sut.LoadAsync();
        sut.Description = "Heel leuk";
        _dialogs.ConfirmAsync(Texts.DescriptionLosesFormattingTitle, Texts.EventDescriptionLosesFormatting, Texts.SaveAnyway, Texts.Cancel).Returns(false);

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _api.DidNotReceiveWithAnyArgs().UpdateEventAsync(default, default!, default);
    }

    [TestMethod]
    public async Task SaveEdit_WithoutLocation_SendsNone()
    {
        // Arrange
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Sut(EventId);
        await sut.LoadAsync();
        sut.ClearLocationCommand.Execute(null);
        sut.HasDeadline = false;
        sut.MaxAttendees = " ";

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).UpdateEventAsync(EventId, Arg.Is<EventSave>(s =>
            s.LocationName == null && s.Latitude == null && s.ResponseDeadline == null && s.MaxAttendees == null), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Save_Invalid_SaysWhy()
    {
        // Arrange
        var sut = await LoadedNewAsync();

        // Act & Assert
        sut.Title = " ";
        sut.Validate().Should().Be(Texts.EventTitleRequired);
        sut.Title = "Kamp";
        sut.Description = "";
        sut.Validate().Should().Be(Texts.EventDescriptionRequired);
        sut.Description = "Leuk";
        sut.EndDate = sut.StartDate.AddDays(-1);
        sut.Validate().Should().Be(Texts.EventEndBeforeStart);
        sut.EndDate = sut.StartDate;
        sut.HasDeadline = true;
        sut.DeadlineDate = sut.StartDate.AddDays(1);
        sut.Validate().Should().Be(Texts.EventDeadlineAfterEnd);
        sut.HasDeadline = false;
        sut.MaxAttendees = "0";
        sut.Validate().Should().Be(Texts.EventMaxAttendeesInvalid);
        sut.MaxAttendees = "tien";
        sut.Validate().Should().Be(Texts.EventMaxAttendeesInvalid);

        await sut.SaveCommand.ExecuteAsync(null);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.EventMaxAttendeesInvalid);
        await _api.DidNotReceiveWithAnyArgs().CreateEventAsync(default!, default);
    }

    [TestMethod]
    public async Task Save_RefusedByTheApi_ShowsItsMessage()
    {
        // Arrange
        _api.CreateEventAsync(Arg.Any<EventSave>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(HttpStatusCode.BadRequest, "Einddatum moet na de startdatum liggen."));
        var sut = await LoadedNewAsync();

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, "Einddatum moet na de startdatum liggen.");
        sut.IsSaving.Should().BeFalse();
        await _navigator.DidNotReceive().CloseAsync();
    }

    [TestMethod]
    public async Task Save_Fails_SaysSo()
    {
        // Arrange
        _api.CreateEventAsync(Arg.Any<EventSave>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = await LoadedNewAsync();

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.EventSaveFailed);
    }

    [TestMethod]
    public void ToUtc_UsesTheTimeZone_AndSkipsTheSummerTimeGap()
    {
        EventEditViewModel.ToUtc(new DateTime(2026, 7, 1), TimeSpan.FromHours(12)).Should().Be(new DateTime(2026, 7, 1, 10, 0, 0));
        // 29 Mar 2026 02:30 doesn't exist in Amsterdam: it becomes 03:30 summer time.
        EventEditViewModel.ToUtc(new DateTime(2026, 3, 29), new TimeSpan(2, 30, 0)).Should().Be(new DateTime(2026, 3, 29, 1, 30, 0));
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(5);
        }
        condition().Should().BeTrue();
    }
    [TestMethod]
    public async Task New_FromAPoll_FillsTheFormAndSendsThePollId()
    {
        // Arrange
        var pollId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        _api.GetEventPollAsync(pollId, Arg.Any<CancellationToken>()).Returns(new EventPollItem
        {
            Id = pollId, Title = "Kerstdiner", Description = "Gezellig eten", IsClosed = true, ChosenOptionId = optionId,
            RequiredRoles = ["Bevers"],
            Options =
            [
                new EventPollOptionItem { Id = Guid.NewGuid(), StartDateTime = new DateTime(2026, 12, 18, 18, 0, 0, DateTimeKind.Utc) },
                new EventPollOptionItem { Id = optionId, StartDateTime = new DateTime(2026, 12, 19, 18, 0, 0, DateTimeKind.Utc) }
            ]
        });
        _api.CreateEventAsync(Arg.Any<EventSave>(), Arg.Any<CancellationToken>()).Returns(Event());
        var sut = new EventEditViewModel(_api, _currentUser, _navigator, _dialogs, _maps, _endpoints, _time, NullLogger<EventEditViewModel>.Instance);
        sut.Initialize(null, pollId);

        // Act
        await sut.LoadAsync();
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        sut.Title.Should().Be("Kerstdiner");
        sut.Description.Should().Be("Gezellig eten");
        sut.StartDate.Should().Be(new DateTime(2026, 12, 19));
        sut.StartTime.Should().Be(TimeSpan.FromHours(19));
        sut.EndTime.Should().Be(TimeSpan.FromHours(20));
        sut.Roles.Single(r => r.Name == "Bevers").IsSelected.Should().BeTrue();
        await _api.Received(1).CreateEventAsync(Arg.Is<EventSave>(s => s.PollId == pollId && s.Title == "Kerstdiner"), Arg.Any<CancellationToken>());
    }
    [TestMethod]
    public async Task SaveNew_Weekly_SendsTheRepeatAndSaysHowManyWereMade()
    {
        _api.CreateEventAsync(Arg.Any<EventSave>(), Arg.Any<CancellationToken>()).Returns(new EventItem { Id = Guid.NewGuid(), CreatedCount = 4 });
        var sut = await LoadedNewAsync();
        sut.StartDate = new DateTime(2026, 11, 12);

        sut.SetRepeatCommand.Execute("weekly");
        sut.RepeatUntil = new DateTime(2026, 12, 3);

        sut.Repeats.Should().BeTrue();
        sut.RepeatPreview.Should().Be("Maakt 4 losse evenementen, de laatste op do 3 dec.");
        await sut.SaveCommand.ExecuteAsync(null);

        await _api.Received(1).CreateEventAsync(Arg.Is<EventSave>(s =>
            s.Repeat == "weekly" && s.RepeatUntil == new DateOnly(2026, 12, 3)), Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync("4 evenementen aangemaakt");
    }

    [TestMethod]
    public async Task SetRepeat_PicksALastDayAndNoneSendsNothing()
    {
        _api.CreateEventAsync(Arg.Any<EventSave>(), Arg.Any<CancellationToken>()).Returns(new EventItem { Id = Guid.NewGuid() });
        var sut = await LoadedNewAsync();

        sut.SetRepeatCommand.Execute("monthly");
        sut.RepeatUntil.Should().Be(sut.StartDate.Date.AddMonths(2));
        sut.SetRepeatCommand.Execute("none");
        sut.RepeatPreview.Should().BeNull();
        await sut.SaveCommand.ExecuteAsync(null);

        await _api.Received(1).CreateEventAsync(Arg.Is<EventSave>(s => s.Repeat == null && s.RepeatUntil == null), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Validate_RefusesARepeatEndingOnTheFirstDay()
    {
        var sut = await LoadedNewAsync();
        sut.SetRepeatCommand.Execute("weekly");
        sut.RepeatUntil = sut.StartDate.Date;

        sut.Validate().Should().Be(Texts.EventRepeatUntilInvalid);
    }

    [TestMethod]
    public async Task Close_Unchanged_ClosesWithoutAsking()
    {
        // Arrange
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Sut(EventId);
        await sut.LoadAsync();

        // Act
        await sut.CloseCommand.ExecuteAsync(null);

        // Assert
        sut.HasUnsavedChanges.Should().BeFalse();
        await _dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!, default!, default!, default!);
        await _navigator.Received(1).CloseAsync();
    }

    [TestMethod]
    public async Task Close_WithChanges_AsksAndStays()
    {
        // Arrange
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Sut(EventId);
        await sut.LoadAsync();
        sut.Roles.First(r => r.Name == "Leiding").IsSelected = false;
        _dialogs.ConfirmAsync(Texts.UnsavedChangesTitle, Texts.UnsavedChangesMessage, Texts.Discard, Texts.Stay).Returns(false);

        // Act
        await sut.CloseCommand.ExecuteAsync(null);

        // Assert
        sut.HasUnsavedChanges.Should().BeTrue();
        await _navigator.DidNotReceive().CloseAsync();
    }

    [TestMethod]
    public async Task Close_WithChanges_Discarded_Closes()
    {
        // Arrange
        var sut = await LoadedNewAsync();
        _dialogs.ConfirmAsync(Texts.UnsavedChangesTitle, Texts.UnsavedChangesMessage, Texts.Discard, Texts.Stay).Returns(true);

        // Act
        await sut.CloseCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(1).CloseAsync();
    }

    [TestMethod]
    public async Task Save_ThenClose_DoesNotAsk()
    {
        // Arrange
        _api.GetEventAsync(EventId, Arg.Any<CancellationToken>()).Returns(Event());
        var sut = Sut(EventId);
        await sut.LoadAsync();
        sut.Title = "Zomerkamp";

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        sut.HasUnsavedChanges.Should().BeFalse();
    }

    [TestMethod]
    public void Close_BeforeLoading_DoesNotAsk()
    {
        // Act / Assert
        Sut(EventId).HasUnsavedChanges.Should().BeFalse();
    }
}
