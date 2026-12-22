using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Auth;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Auth;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

/// <summary>The onboarding checklist on the Profiel tab (<see cref="ProfileViewModel"/>, <see cref="OnboardingChecklist"/>).</summary>
[TestClass]
public class ProfileOnboardingTests
{
    private static readonly OnboardingState NothingDone = new(false, false, false, false, false);

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IPhotoPicker _photoPicker = Substitute.For<IPhotoPicker>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IPushPlatform _platform = Substitute.For<IPushPlatform>();
    private readonly InMemorySettingsStore _settings = new();

    internal static PushRegistration CreatePush(ISssklApi api, IPushPlatform platform, InMemorySettingsStore settings) =>
        new(platform, api,
            new AuthSession(new InMemoryTokenStore(new TokenSet("access", "refresh")), Substitute.For<ITokenRefresher>(), NullLogger<AuthSession>.Instance),
            settings, NullLogger<PushRegistration>.Instance);

    [TestInitialize]
    public void Setup()
    {
        _platform.IsAvailable.Returns(true);
        _platform.Platform.Returns("Android");
        _platform.RequestPermissionAsync().Returns(true);
        _platform.GetTokenAsync(Arg.Any<CancellationToken>()).Returns("tok-1");
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Nieuw Lid", Roles = [RoleNames.User] });
        _api.GetStatsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new UserStats());
        _api.GetAchievementEntriesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).Returns(NothingDone);
    }

    private ProfileViewModel CreateSut() => new(
        _api,
        new CurrentUserService(_api),
        _dialogs,
        _photoPicker,
        _navigator,
        new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")),
        CreatePush(_api, _platform, _settings),
        new SSSKL.Mobile.Presentation.Services.NotificationInbox(_api, NullLogger<SSSKL.Mobile.Presentation.Services.NotificationInbox>.Instance),
        NullLogger<ProfileViewModel>.Instance);

    [TestMethod]
    public async Task Load_NewMember_ShowsTheFourSteps()
    {
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.ShowOnboarding.Should().BeTrue();
        sut.OnboardingSteps.Select(s => s.Kind).Should().Equal(
            OnboardingStepKind.Passkey, OnboardingStepKind.Push, OnboardingStepKind.Picture, OnboardingStepKind.Calendar);
        sut.OnboardingProgress.Should().Be("0 van 4 gedaan");
    }

    [TestMethod]
    public async Task Load_PushCountsAsOnOnlyWhenThisDeviceIsRegistered()
    {
        // The server says some device or browser gets pushes; this phone isn't registered.
        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).Returns(NothingDone with { HasPush = true, HasPasskey = true });
        var sut = CreateSut();

        await sut.LoadAsync();
        sut.OnboardingSteps.Single(s => s.Kind == OnboardingStepKind.Push).IsDone.Should().BeFalse();

        _settings.Set("push.token", "tok-1");
        await sut.LoadAsync();
        sut.OnboardingSteps.Single(s => s.Kind == OnboardingStepKind.Push).IsDone.Should().BeTrue();
        sut.OnboardingProgress.Should().Be("2 van 4 gedaan");
    }

    [TestMethod]
    public async Task Load_WithoutPushInThisBuild_LeavesThePushStepOut()
    {
        _platform.IsAvailable.Returns(false);
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.OnboardingSteps.Should().NotContain(s => s.Kind == OnboardingStepKind.Push);
        sut.OnboardingProgress.Should().Be("0 van 3 gedaan");
    }

    [TestMethod]
    public async Task Load_AllDoneOrDismissed_HidesTheChecklist()
    {
        _settings.Set("push.token", "tok-1");
        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).Returns(new OnboardingState(true, true, true, true, false));
        var sut = CreateSut();
        await sut.LoadAsync();
        sut.ShowOnboarding.Should().BeFalse();

        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).Returns(NothingDone with { Dismissed = true });
        await sut.LoadAsync();
        sut.ShowOnboarding.Should().BeFalse();
    }

    [TestMethod]
    public async Task Load_KioskAccount_NeverAsks()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "k", FullName = "Kassa", Roles = [RoleNames.User, RoleNames.Kiosk] });
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.ShowOnboarding.Should().BeFalse();
        await _api.DidNotReceiveWithAnyArgs().GetOnboardingAsync(default);
    }

    [TestMethod]
    public async Task Load_OnboardingFails_TheProfileStillLoads()
    {
        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.HasLoadError.Should().BeFalse();
        sut.HasLoaded.Should().BeTrue();
        sut.ShowOnboarding.Should().BeFalse();
    }

    [TestMethod]
    public async Task Steps_OpenTheRightPlaces()
    {
        var sut = CreateSut();
        await sut.LoadAsync();
        OnboardingStepItem Step(OnboardingStepKind kind) => sut.OnboardingSteps.Single(s => s.Kind == kind);

        await sut.OpenOnboardingStepCommand.ExecuteAsync(Step(OnboardingStepKind.Passkey));
        await sut.OpenOnboardingStepCommand.ExecuteAsync(Step(OnboardingStepKind.Calendar));

        await _navigator.Received(1).OpenAsync("settings?tab=security");
        await _navigator.Received(1).OpenAsync("events");
    }

    [TestMethod]
    public async Task PushStep_RegistersThisDeviceAndTicks()
    {
        var sut = CreateSut();
        await sut.LoadAsync();

        await sut.OpenOnboardingStepCommand.ExecuteAsync(sut.OnboardingSteps.Single(s => s.Kind == OnboardingStepKind.Push));

        await _api.Received(1).RegisterDeviceAsync(new DeviceRegistration("tok-1", "Android"), Arg.Any<CancellationToken>());
        sut.OnboardingSteps.Single(s => s.Kind == OnboardingStepKind.Push).IsDone.Should().BeTrue();
    }

    [TestMethod]
    public async Task PushStep_Blocked_OpensTheSystemSettings()
    {
        _settings.Set("push.permissionAsked", "true");
        _platform.AreNotificationsAllowedAsync().Returns(false);
        var sut = CreateSut();
        await sut.LoadAsync();

        await sut.OpenOnboardingStepCommand.ExecuteAsync(sut.OnboardingSteps.Single(s => s.Kind == OnboardingStepKind.Push));

        _platform.Received(1).OpenSystemSettings();
        await _api.DidNotReceiveWithAnyArgs().RegisterDeviceAsync(default!, default);
    }

    [TestMethod]
    public async Task PictureStep_PicksAPhoto()
    {
        _photoPicker.PickAsync().Returns(new PickedPhoto("foto.jpg", "image/jpeg", [1, 2, 3]));
        var sut = CreateSut();
        await sut.LoadAsync();

        await sut.OpenOnboardingStepCommand.ExecuteAsync(sut.OnboardingSteps.Single(s => s.Kind == OnboardingStepKind.Picture));

        await _api.ReceivedWithAnyArgs(1).UploadProfilePictureAsync(default!, default);
    }

    [TestMethod]
    public async Task Dismiss_HidesAtOnceAndTellsTheApi_EvenWhenOffline()
    {
        _api.DismissOnboardingAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();
        await sut.LoadAsync();

        await sut.DismissOnboardingCommand.ExecuteAsync(null);

        sut.ShowOnboarding.Should().BeFalse();
        await _api.Received(1).DismissOnboardingAsync(Arg.Any<CancellationToken>());
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    public void Step_Semantics_SayWhenDone()
    {
        var steps = OnboardingChecklist.Build(NothingDone with { HasProfilePicture = true }, pushAvailable: true, pushRegistered: false);

        steps.Single(s => s.Kind == OnboardingStepKind.Picture).Semantics.Should().Be($"{Texts.OnboardingPicture}, {Texts.OnboardingDone}");
        steps.Single(s => s.Kind == OnboardingStepKind.Passkey).Semantics.Should().Be(Texts.OnboardingPasskey);
    }
}
