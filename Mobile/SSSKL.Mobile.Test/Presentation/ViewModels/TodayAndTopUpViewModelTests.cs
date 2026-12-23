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

/// <summary>Kassa's "Vandaag" strip and the admins' top-up sheet.</summary>
[TestClass]
public class TodayAndTopUpViewModelTests
{
    // 18 Dec 2026, 18:00 UTC = 19:00 in Amsterdam
    public TestContext TestContext { get; set; } = null!;

    private static readonly DateTime Now = new(2026, 12, 18, 18, 0, 0, DateTimeKind.Utc);

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IHaptics _haptics = Substitute.For<IHaptics>();
    private readonly ISettingsStore _settings = Substitute.For<ISettingsStore>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(Now));
    private CurrentUserService _currentUser = null!;

    private async Task SignInAsync(params string[] roles)
    {
        _currentUser = new CurrentUserService(_api);
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik Zelf", Roles = roles });
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
    }

    private TodayStripViewModel Strip() =>
        new(_api, _currentUser, _settings, _navigator, _dialogs, _haptics, _time, NullLogger<TodayStripViewModel>.Instance);

    private static EventItem Event(string? response = null, int startsInMinutes = 90, bool full = false, bool closed = false) => new()
    {
        Id = Guid.NewGuid(), Title = "Kerstborrel", StartDateTime = Now.AddMinutes(startsInMinutes), EndDateTime = Now.AddHours(4),
        LocationName = "Clubhuis", UserResponse = response, IsFull = full, ResponsesClosed = closed
    };

    private static EventPollItem Poll(DateTime? deadline) => new() { Id = Guid.NewGuid(), Title = "Weekend weg", Deadline = deadline };

    private void Today(params object[] items) =>
        _api.GetTodayAsync(Arg.Any<CancellationToken>()).Returns(new TodayOverview
        {
            Date = "2026-12-18",
            Events = items.OfType<EventItem>().ToList(),
            OpenPolls = items.OfType<EventPollItem>().ToList()
        });

    [TestMethod]
    public async Task Strip_ShowsTheEventWithTimeAndPlace_ThenThePoll()
    {
        await SignInAsync(RoleNames.User);
        var e = Event();
        var poll = Poll(new DateTime(2026, 12, 20, 19, 0, 0, DateTimeKind.Utc));
        Today(e, poll);
        var sut = Strip();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.IsVisible.Should().BeTrue();
        sut.Items.Should().HaveCount(2);
        sut.Items[0].Should().Match<TodayItem>(i =>
            i.Id == e.Id && !i.IsPoll && i.Badge == "20:30" && i.Detail == "tot 23:00 · Clubhuis" && i.Status == Texts.TodayQuestion && i.CanAnswer && i.CanAccept);
        sut.Items[1].Should().Match<TodayItem>(i => i.IsPoll && i.Detail == "Invullen vóór zo 20 dec, 20:00" && i.Route == $"events/polls/{poll.Id}");
    }

    [TestMethod]
    public async Task Strip_ShowsBirthdays_EvenWithNothingElseOn()
    {
        await SignInAsync(RoleNames.User);
        _api.GetTodayAsync(Arg.Any<CancellationToken>()).Returns(new TodayOverview
        {
            Date = "2026-12-18",
            Birthdays = [new TodayBirthday { UserId = "s", Name = "Sanne B" }, new TodayBirthday { UserId = "b", Name = "Bram V" }]
        });
        var sut = Strip();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.IsVisible.Should().BeTrue();
        sut.Items.Should().BeEmpty();
        sut.BirthdayText.Should().Be("Gefeliciteerd, Sanne B en Bram V!");
    }

    [TestMethod]
    public void DescribeBirthdays_CongratulatesYouFirst()
    {
        TodayStripViewModel.DescribeBirthdays([new TodayBirthday { UserId = "me", Name = "Ik" }], "me").Should().Be(Texts.BirthdayYou);
        TodayStripViewModel.DescribeBirthdays(
            [new TodayBirthday { UserId = "me", Name = "Ik" }, new TodayBirthday { UserId = "a", Name = "A" }, new TodayBirthday { UserId = "b", Name = "B" }], "me")
            .Should().Be("Gefeliciteerd, jij en A en B!");
        TodayStripViewModel.DescribeBirthdays([], "me").Should().BeNull();
        TodayStripViewModel.JoinNames(["A", "B", "C"]).Should().Be("A, B en C");
    }

    [TestMethod]
    public async Task Strip_RunningEventSaysNow_AndShowsTheAnswerGiven()
    {
        await SignInAsync(RoleNames.User);
        Today(Event(EventResponse.Accepted, startsInMinutes: -30));
        var sut = Strip();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.Items[0].Should().Match<TodayItem>(i => i.Badge == Texts.TodayNow && i.Status == Texts.TodayGoing && i.IsGoing && !i.CanAnswer);
    }

    [TestMethod]
    public async Task Strip_FullOrClosedEvents()
    {
        await SignInAsync(RoleNames.User);
        Today(Event(full: true), Event(closed: true));
        var sut = Strip();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.Items[0].Should().Match<TodayItem>(i => i.Status == Texts.TodayFull && i.CanAnswer && !i.CanAccept);
        sut.Items[1].Should().Match<TodayItem>(i => i.Status == Texts.TodayClosed && !i.CanAnswer);
    }

    [TestMethod]
    public async Task Strip_Accept_SavesTheRsvpAndUpdatesTheCard()
    {
        await SignInAsync(RoleNames.User);
        var e = Event();
        Today(e);
        var sut = Strip();
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.AcceptCommand.ExecuteAsync(sut.Items[0]);

        await _api.Received(1).RespondToEventAsync(e.Id, EventResponse.Accepted, Arg.Any<CancellationToken>());
        sut.Items[0].Should().Match<TodayItem>(i => i.IsGoing && !i.CanAnswer && i.Status == Texts.TodayGoing);
        _haptics.Received(1).Success();
        sut.Answering.Should().BeNull();
    }

    [TestMethod]
    public async Task Strip_Decline_RefusedShowsTheApiMessage()
    {
        await SignInAsync(RoleNames.User);
        Today(Event());
        _api.RespondToEventAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(HttpStatusCode.Conflict, "Aanmelden is gesloten"));
        var sut = Strip();
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.DeclineCommand.ExecuteAsync(sut.Items[0]);

        await _dialogs.Received(1).AlertAsync(Texts.Error, "Aanmelden is gesloten");
        sut.Items[0].CanAnswer.Should().BeTrue();
    }

    [TestMethod]
    public async Task Strip_Dismiss_HidesForTheRestOfTheDay()
    {
        await SignInAsync(RoleNames.User);
        Today(Event());
        var sut = Strip();
        await sut.LoadCommand.ExecuteAsync(null);

        sut.DismissCommand.Execute(null);

        sut.IsVisible.Should().BeFalse();
        _settings.Received(1).Set(TodayStripViewModel.DismissedKeyPrefix + "me", "2026-12-18");

        _settings.Get(TodayStripViewModel.DismissedKeyPrefix + "me").Returns("2026-12-18");
        await sut.LoadCommand.ExecuteAsync(null);
        sut.IsVisible.Should().BeFalse();
    }

    [TestMethod]
    public async Task Strip_ShowsAgainTheNextDay()
    {
        await SignInAsync(RoleNames.User);
        _settings.Get(TodayStripViewModel.DismissedKeyPrefix + "me").Returns("2026-12-17");
        Today(Event());
        var sut = Strip();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.IsVisible.Should().BeTrue();
    }

    [TestMethod]
    [DataRow(RoleNames.Kiosk)]
    [DataRow(RoleNames.Guest)]
    [DataRow(RoleNames.Reviewer)]
    public async Task Strip_NotForKiosksGuestsOrReviewers(string role)
    {
        // Kiosk accounts also have the User role.
        await SignInAsync(role == RoleNames.Kiosk ? [RoleNames.User, role] : [role]);
        var sut = Strip();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.IsVisible.Should().BeFalse();
        await _api.DidNotReceive().GetTodayAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Strip_NothingToday_OrAFailedLoad_HidesIt()
    {
        await SignInAsync(RoleNames.Admin);
        Today();
        var sut = Strip();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.IsVisible.Should().BeFalse();

        _api.GetTodayAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        await sut.LoadCommand.ExecuteAsync(null);
        sut.IsVisible.Should().BeFalse();
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    public async Task Strip_Open_GoesToTheEventOrPoll()
    {
        await SignInAsync(RoleNames.User);
        var e = Event();
        Today(e);
        var sut = Strip();
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.OpenCommand.ExecuteAsync(sut.Items[0]);

        await _navigator.Received(1).OpenAsync($"events/{e.Id}");
    }

    // Top-up sheet

    private AdminTopUpViewModel TopUp()
    {
        var sut = new AdminTopUpViewModel(_api, _dialogs, _haptics, NullLogger<AdminTopUpViewModel>.Instance);
        sut.Prepare(new TopUpTarget("u1", "anna", "Anna de Vries", 5m));
        return sut;
    }

    [TestMethod]
    public void TopUp_ShowsTheMemberAndTheSaldoAfter()
    {
        var sut = TopUp();

        sut.Title.Should().Be("Opwaarderen voor Anna de Vries");
        sut.CurrentSaldoText.Should().Be("Huidig saldo € 5,00");
        sut.HasAfter.Should().BeFalse();
        sut.SubmitCommand.CanExecute(null).Should().BeFalse();

        sut.SetAmountCommand.Execute(sut.QuickAmounts[1]);

        sut.AmountText.Should().Be("20");
        sut.AfterText.Should().Be("Daarna € 25,00");
        sut.SubmitCommand.CanExecute(null).Should().BeTrue();
        sut.QuickAmounts.Select(a => a.Label).Should().Equal("€ 10,00", "€ 20,00", "€ 50,00");
    }

    [TestMethod]
    public async Task TopUp_Submit_BooksItWithTheNote_AndCloses()
    {
        var sut = TopUp();
        bool? result = null;
        sut.Completed += (_, booked) => result = booked;
        sut.AmountText = "12,50";
        sut.Description = "  Contant  ";

        await sut.SubmitCommand.ExecuteAsync(null);

        await _api.Received(1).CreateTopUpAsync(new TopUpCreate("anna", 12.50m, "Contant"), Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync("€ 12,50 opgewaardeerd voor Anna de Vries");
        _haptics.Received(1).Success();
        result.Should().BeTrue();
    }

    [TestMethod]
    public async Task TopUp_EmptyNote_IsSentAsNone()
    {
        var sut = TopUp();
        sut.AmountText = "10";

        await sut.SubmitCommand.ExecuteAsync(null);

        await _api.Received(1).CreateTopUpAsync(new TopUpCreate("anna", 10m, null), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [DataRow("abc")]
    [DataRow("1,234")]
    [DataRow("-5")]
    public async Task TopUp_InvalidAmount_IsRefusedWithoutCallingTheApi(string amount)
    {
        var sut = TopUp();
        sut.AmountText = amount;

        await sut.SubmitCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.TopUpInvalidAmount);
        await _api.DidNotReceiveWithAnyArgs().CreateTopUpAsync(default!, TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task TopUp_AboveTheMaximum_IsRefused()
    {
        var sut = TopUp();
        sut.AmountText = "1500";

        await sut.SubmitCommand.ExecuteAsync(null);

        sut.HasAfter.Should().BeFalse();
        await _dialogs.Received(1).AlertAsync(Texts.Error, "Maximaal € 1.000,00 per keer.");
        await _api.DidNotReceiveWithAnyArgs().CreateTopUpAsync(default!, TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task TopUp_NoAnswer_WarnsItMayHaveBeenBooked()
    {
        var sut = TopUp();
        bool? result = null;
        sut.Completed += (_, booked) => result = booked;
        _api.CreateTopUpAsync(Arg.Any<TopUpCreate>(), Arg.Any<CancellationToken>()).ThrowsAsync(new TaskCanceledException());
        sut.AmountText = "10";

        await sut.SubmitCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.TopUpUnknown);
        result.Should().BeNull();
        sut.IsSubmitting.Should().BeFalse();
    }

    [TestMethod]
    public async Task TopUp_Refused_ShowsTheApiMessage()
    {
        var sut = TopUp();
        _api.CreateTopUpAsync(Arg.Any<TopUpCreate>(), Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(HttpStatusCode.NotFound, "Lid niet gevonden"));
        sut.AmountText = "10";

        await sut.SubmitCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, "Lid niet gevonden");
    }

    // Saldolijst: admins choose between the profile and topping up

    private SaldoListViewModel SaldoList() =>
        new(_api, _currentUser, _navigator, _dialogs, new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")),
            NullLogger<SaldoListViewModel>.Instance);

    private async Task<SaldoListViewModel> LoadedSaldoListAsync()
    {
        _api.GetUsersAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new Page<UserSummary>
        {
            Items = [new UserSummary { Id = "u1", UserName = "anna", FullName = "Anna de Vries", Saldo = -3m }],
            TotalCount = 1
        });
        var sut = SaldoList();
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }

    [TestMethod]
    public async Task SaldoList_Admin_SeesTheTotalOfAllSaldos()
    {
        await SignInAsync(RoleNames.Admin);
        _api.GetUsersAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new Page<UserSummary>
        {
            Items =
            [
                new UserSummary { Id = "u1", FullName = "Anna", Saldo = -30.25m },
                new UserSummary { Id = "u2", FullName = "Bert", Saldo = 12.5m },
            ],
            TotalCount = 2
        });
        var sut = SaldoList();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.ShowsTotal.Should().BeTrue();
        sut.TotalSaldo.Should().Be("€ -17,75");
        sut.IsTotalNegative.Should().BeTrue();
    }

    [TestMethod]
    public async Task SaldoList_Member_SeesNoTotal()
    {
        await SignInAsync(RoleNames.User);

        var sut = await LoadedSaldoListAsync();

        sut.ShowsTotal.Should().BeFalse();
    }

    [TestMethod]
    public async Task SaldoList_Admin_TopsUpFromTheList_AndReloads()
    {
        await SignInAsync(RoleNames.Admin);
        var sut = await LoadedSaldoListAsync();
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.TopUpAction);
        _navigator.ShowTopUpAsync(Arg.Any<TopUpTarget>()).Returns(true);

        await sut.OpenCommand.ExecuteAsync(sut.Members[0]);

        await _navigator.Received(1).ShowTopUpAsync(new TopUpTarget("u1", "anna", "Anna de Vries", -3m));
        await _api.Received(2).GetUsersAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _navigator.DidNotReceive().OpenAsync(Arg.Any<string>());
    }

    [TestMethod]
    public async Task SaldoList_Admin_CanStillOpenTheProfile()
    {
        await SignInAsync(RoleNames.Admin);
        var sut = await LoadedSaldoListAsync();
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.TopUpViewProfile);

        await sut.OpenCommand.ExecuteAsync(sut.Members[0]);

        await _navigator.Received(1).OpenAsync("users/u1");
        await _navigator.DidNotReceiveWithAnyArgs().ShowTopUpAsync(default!);
    }

    [TestMethod]
    public async Task SaldoList_Member_OpensTheProfileStraightAway()
    {
        await SignInAsync(RoleNames.User);
        var sut = await LoadedSaldoListAsync();

        await sut.OpenCommand.ExecuteAsync(sut.Members[0]);

        await _navigator.Received(1).OpenAsync("users/u1");
        await _dialogs.DidNotReceiveWithAnyArgs().ActionSheetAsync(default, default!, default, default!);
    }

    [TestMethod]
    public async Task Profile_Admin_TopsUpTheMember_AndReloads()
    {
        await SignInAsync(RoleNames.Admin);
        _api.GetUserProfileAsync("u1", Arg.Any<CancellationToken>())
            .Returns(new UserSummary { Id = "u1", UserName = "anna", FullName = "Anna de Vries", Saldo = 2m });
        _navigator.ShowTopUpAsync(Arg.Any<TopUpTarget>()).Returns(true);
        var sut = new UserProfileViewModel(_api, _currentUser, _navigator, _dialogs,
            new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), NullLogger<UserProfileViewModel>.Instance);
        sut.Initialize("u1");
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.TopUpCommand.ExecuteAsync(null);

        await _navigator.Received(1).ShowTopUpAsync(new TopUpTarget("u1", "anna", "Anna de Vries", 2m));
        await _api.Received(2).GetUserProfileAsync("u1", Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Profile_Member_CannotTopUp()
    {
        await SignInAsync(RoleNames.User);
        _api.GetUserProfileAsync("u1", Arg.Any<CancellationToken>()).Returns(new UserSummary { Id = "u1", UserName = "anna" });
        var sut = new UserProfileViewModel(_api, _currentUser, _navigator, _dialogs,
            new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")), NullLogger<UserProfileViewModel>.Instance);
        sut.Initialize("u1");
        await sut.LoadCommand.ExecuteAsync(null);

        await sut.TopUpCommand.ExecuteAsync(null);

        await _navigator.DidNotReceiveWithAnyArgs().ShowTopUpAsync(default!);
    }
}
