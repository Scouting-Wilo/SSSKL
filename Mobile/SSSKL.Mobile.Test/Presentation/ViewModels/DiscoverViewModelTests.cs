using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.ViewModels;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

/// <summary>"Ontdek SSSKL" (<see cref="DiscoverViewModel"/>) and when it opens by itself (<see cref="FeatureTour"/>).</summary>
[TestClass]
public class DiscoverViewModelTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IPushPlatform _platform = Substitute.For<IPushPlatform>();
    private readonly InMemorySettingsStore _settings = new();

    private static CurrentUser Member(bool pending = true) =>
        new() { Id = "me", Name = "Sam", FullName = "Sam Lid", Roles = [RoleNames.User], FeatureTourPending = pending };

    [TestInitialize]
    public void Setup()
    {
        _platform.IsAvailable.Returns(true);
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(Member());
        _api.CanAccessQuotesAsync(Arg.Any<CancellationToken>()).Returns(true);
        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).Returns(new OnboardingState(true, false, false, false, Dismissed: true));
    }

    private DiscoverViewModel CreateSut() => new(
        _api,
        new CurrentUserService(_api),
        _navigator,
        ProfileOnboardingTests.CreatePush(_api, _platform, _settings),
        NullLogger<DiscoverViewModel>.Instance);

    [TestMethod]
    public async Task Load_Member_GreetsShowsEverythingAndTheChecklistEvenWhenClosed()
    {
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.Greeting.Should().StartWith("Hoi Sam!");
        sut.IsMember.Should().BeTrue();
        sut.Features.Select(f => f.Path).Should().Equal(
            "pos", "orders/saldo", "orders/transfer", "orders/personal", "events", "quotes", "leaderboard", "achievements", "stats",
            "users", "notifications", NativeRoutes.ChooserPath, SettingsViewModel.SecurityPath);
        sut.ShowOnboarding.Should().BeTrue();
        sut.OnboardingProgress.Should().Be("1 van 4 gedaan");
    }

    [TestMethod]
    public async Task Load_Pending_MarksSeenOnce()
    {
        var sut = CreateSut();

        await sut.LoadAsync();
        await sut.LoadAsync();

        await _api.Received(1).MarkFeatureTourSeenAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Load_AlreadySeen_DoesNotMarkAgain()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(Member(pending: false));

        await CreateSut().LoadAsync();

        await _api.DidNotReceive().MarkFeatureTourSeenAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Load_Guest_NoKassaNoChecklistNoQuotesWhenLimited()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "g", Roles = [RoleNames.Guest] });
        _api.CanAccessQuotesAsync(Arg.Any<CancellationToken>()).Returns(false);
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.IsMember.Should().BeFalse();
        sut.ShowOnboarding.Should().BeFalse();
        sut.Features.Select(f => f.Path).Should().NotContain(["pos", "orders/saldo", "stats", "quotes"]);
    }

    [TestMethod]
    public async Task Load_ApiFailures_StillShowThePage()
    {
        _api.MarkFeatureTourSeenAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(System.Net.HttpStatusCode.NotFound, "Not found"));
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.Features.Should().NotBeEmpty();
        sut.ShowOnboarding.Should().BeFalse();
    }

    [TestMethod]
    public async Task Tiles_OpenTheirRoute()
    {
        var sut = CreateSut();
        await sut.LoadAsync();

        await sut.OpenFeatureCommand.ExecuteAsync(sut.Features.First(f => f.Path == "events"));
        await sut.StartCommand.ExecuteAsync(null);

        await _navigator.Received(1).OpenAsync("events");
        await _navigator.Received(1).OpenAsync("pos");
    }

    [TestMethod]
    public async Task Steps_OpenWhereTheyAreDone()
    {
        var sut = CreateSut();
        await sut.LoadAsync();

        await sut.OpenOnboardingStepCommand.ExecuteAsync(sut.OnboardingSteps.First(s => s.Kind == OnboardingStepKind.Picture));
        await sut.OpenOnboardingStepCommand.ExecuteAsync(sut.OnboardingSteps.First(s => s.Kind == OnboardingStepKind.Calendar));
        // Done already: nothing happens.
        await sut.OpenOnboardingStepCommand.ExecuteAsync(sut.OnboardingSteps.First(s => s.Kind == OnboardingStepKind.Passkey));

        await _navigator.Received(1).OpenAsync("profile");
        await _navigator.Received(1).OpenAsync("events");
        await _navigator.DidNotReceive().OpenAsync(SettingsViewModel.SecurityPath);
    }

    [TestMethod]
    [DataRow(new[] { RoleNames.User }, true, true)]
    [DataRow(new[] { RoleNames.User }, false, false)]
    [DataRow(new[] { RoleNames.User, RoleNames.Kiosk }, true, false)]
    [DataRow(new[] { RoleNames.Guest }, true, false)]
    public void FeatureTour_OpensOnlyForMembersWhoHaventSeenIt(string[] roles, bool pending, bool expected)
    {
        FeatureTour.ShouldOpen(new CurrentUser { Roles = roles, FeatureTourPending = pending }).Should().Be(expected);
        FeatureTour.ShouldOpen(null).Should().BeFalse();
    }

    [TestMethod]
    public void BuildFeatures_LeavesOutSwitchedOffFeatures()
    {
        var user = new CurrentUser
        {
            Id = "me",
            DisabledFeatures = [AppFeatures.SaldoTransfers, AppFeatures.Events, AppFeatures.Quotes, AppFeatures.Achievements, AppFeatures.Chooser],
        };

        var paths = DiscoverViewModel.BuildFeatures(isMember: true, canAccessQuotes: true, user).Select(f => f.Path).ToList();

        paths.Should().NotContain([NativeRoutes.SaldoTransferPath, "events", "quotes", "achievements", NativeRoutes.ChooserPath]);
        paths.Should().Contain(["pos", "leaderboard", "stats"]);
        DiscoverViewModel.BuildFeatures(isMember: true, canAccessQuotes: true, new CurrentUser { Id = "me" })
            .Should().HaveCount(DiscoverViewModel.BuildFeatures(isMember: true, canAccessQuotes: true).Count);
    }
}
