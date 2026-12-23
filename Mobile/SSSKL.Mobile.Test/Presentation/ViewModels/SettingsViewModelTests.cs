using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute.ExceptionExtensions;
using NSubstitute;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Auth;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Core.Security;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class SettingsViewModelTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly ISettingsStore _store = Substitute.For<ISettingsStore>();
    private readonly IThemeApplier _applier = Substitute.For<IThemeApplier>();
    private readonly IPushPlatform _pushPlatform = Substitute.For<IPushPlatform>();
    private readonly InMemorySettingsStore _settings = new();
    private readonly IDeviceAuthenticator _device = Substitute.For<IDeviceAuthenticator>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    public SettingsViewModelTests() => _time.SetLocalTimeZone(TimeZoneInfo.Utc);

    private static readonly CurrentUser Jan = new()
    {
        Id = "u1", UserName = "jan", FullName = "Jan Jansen", Name = "Jan", Surname = "Jansen",
        PhoneNumber = "0612345678", Email = "jan@example.com", EmailConfirmed = true,
        Roles = [RoleNames.User, RoleNames.Kiosk]
    };

    [TestInitialize]
    public void Setup()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(Jan);
        _api.GetTwoFactorStatusAsync(Arg.Any<CancellationToken>()).Returns(new TwoFactorStatus { IsTwoFactorEnabled = true });
        _api.GetNotificationPreferencesAsync(Arg.Any<CancellationToken>()).Returns(
            [new NotificationPreference("Orders", true), new NotificationPreference("Quotes", false)]);
        _pushPlatform.IsAvailable.Returns(true);
        _pushPlatform.AreNotificationsAllowedAsync().Returns(true);
    }

    private SettingsViewModel CreateSut() => new(
        _api, new CurrentUserService(_api), _dialogs, _navigator, new ThemePreference(_store, _applier),
        new FestivePreference(_api, _settings, _time, NullLogger<FestivePreference>.Instance),
        new PushRegistration(_pushPlatform, _api,
            new AuthSession(new InMemoryTokenStore(), Substitute.For<ITokenRefresher>(), NullLogger<AuthSession>.Instance),
            _settings, NullLogger<PushRegistration>.Instance),
        new AppLock(_settings, _device, _time),
        NullLogger<SettingsViewModel>.Instance);

    [TestMethod]
    public async Task AppLock_ShowsOnlyWhenThePhoneHasAScreenLock()
    {
        _device.IsAvailableAsync().Returns(false);
        var sut = CreateSut();
        await sut.LoadAsync();
        sut.ShowAppLock.Should().BeFalse();

        _device.IsAvailableAsync().Returns(true);
        sut = CreateSut();
        await sut.LoadAsync();
        sut.ShowAppLock.Should().BeTrue();
    }

    [TestMethod]
    public async Task AppLock_FailedCheck_TurnsTheSwitchBack()
    {
        _device.IsAvailableAsync().Returns(true);
        _device.AuthenticateAsync(Arg.Any<string>()).Returns(false);
        var sut = CreateSut();

        await sut.SetAppLockAsync(true);

        sut.AppLockEnabled.Should().BeFalse();
        await _dialogs.Received(1).AlertAsync(Texts.AppLockTitle, Texts.AppLockNotTurnedOn);
    }

    [TestMethod]
    public async Task AppLock_SuccessfulCheck_TurnsItOn()
    {
        _device.IsAvailableAsync().Returns(true);
        _device.AuthenticateAsync(Texts.AppLockConfirmReason).Returns(true);
        var sut = CreateSut();

        await sut.SetAppLockAsync(true);

        _settings.Get(AppLock.EnabledStoreKey).Should().Be("on");
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    public async Task LoadAsync_ShowsASwitchPerNotificationType()
    {
        var sut = CreateSut();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.NotificationToggles.Select(t => (t.Type, t.IsEnabled)).Should().Equal(("Orders", true), ("Quotes", false));
        sut.NotificationToggles[0].Title.Should().Be("Bestellingen voor jou");
        sut.Permission.Should().Be(PushPermission.Allowed);
        sut.PushStatus.Should().Be(Texts.PushAllowed);

        // A reload keeps the same switches.
        var first = sut.NotificationToggles[0];
        await sut.LoadCommand.ExecuteAsync(null);
        sut.NotificationToggles[0].Should().BeSameAs(first);
    }

    [TestMethod]
    public async Task Toggle_SavesThatType()
    {
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);

        sut.NotificationToggles[1].IsEnabled = true;

        await _api.Received(1).UpdateNotificationPreferencesAsync(
            Arg.Is<IReadOnlyList<NotificationPreference>>(p => p.Single() == new NotificationPreference("Quotes", true)), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Toggle_SaveFails_PutsTheSwitchBackAndToasts()
    {
        _api.UpdateNotificationPreferencesAsync(Arg.Any<IReadOnlyList<NotificationPreference>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);

        sut.NotificationToggles[0].IsEnabled = false;

        sut.NotificationToggles[0].IsEnabled.Should().BeTrue();
        await _dialogs.Received(1).ToastAsync(Texts.PushSaveFailed);
        await _api.Received(1).UpdateNotificationPreferencesAsync(Arg.Any<IReadOnlyList<NotificationPreference>>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LoadAsync_PushNotInThisBuild_SaysSo()
    {
        _pushPlatform.IsAvailable.Returns(false);
        var sut = CreateSut();

        await sut.LoadCommand.ExecuteAsync(null);

        sut.PushUnavailable.Should().BeTrue();
        sut.NotificationToggles.Should().HaveCount(2);
    }

    [TestMethod]
    public async Task LoadAsync_NotificationsBlocked_OffersTheSystemSettings()
    {
        _pushPlatform.AreNotificationsAllowedAsync().Returns(false);
        _settings.Set(PushRegistration.PermissionAskedKey, "true");
        var sut = CreateSut();

        await sut.LoadCommand.ExecuteAsync(null);
        await sut.PushActionCommand.ExecuteAsync(null);

        sut.Permission.Should().Be(PushPermission.Blocked);
        sut.PushStatus.Should().Be(Texts.PushBlocked);
        sut.PushActionText.Should().Be(Texts.PushOpenSettings);
        sut.PushIcon.Should().Be(Icons.BellOff);
        _pushPlatform.Received(1).OpenSystemSettings();
    }

    [TestMethod]
    public async Task PushAction_NotAskedYet_AsksAndRegisters()
    {
        _pushPlatform.AreNotificationsAllowedAsync().Returns(false);
        _pushPlatform.RequestPermissionAsync().Returns(true);
        _pushPlatform.GetTokenAsync(Arg.Any<CancellationToken>()).Returns("tok");
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.PushActionText.Should().Be(Texts.PushAllow);

        _pushPlatform.AreNotificationsAllowedAsync().Returns(true);
        await sut.PushActionCommand.ExecuteAsync(null);

        sut.Permission.Should().Be(PushPermission.Allowed);
        _pushPlatform.DidNotReceive().OpenSystemSettings();
        await _api.Received(1).RegisterDeviceAsync(Arg.Is<DeviceRegistration>(d => d.Token == "tok"), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task RefreshPermission_TurnedOnInTheSystemSettings_RegistersTheToken()
    {
        _pushPlatform.AreNotificationsAllowedAsync().Returns(false);
        _pushPlatform.RequestPermissionAsync().Returns(true);
        _pushPlatform.GetTokenAsync(Arg.Any<CancellationToken>()).Returns("tok");
        _settings.Set(PushRegistration.PermissionAskedKey, "true");
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);

        _pushPlatform.AreNotificationsAllowedAsync().Returns(true);
        await sut.RefreshPermissionAsync();

        sut.Permission.Should().Be(PushPermission.Allowed);
        await _api.Received(1).RegisterDeviceAsync(Arg.Any<DeviceRegistration>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LoadAsync_ShowsProfileAndAccountStatus()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.Name.Should().Be("Jan");
        sut.Surname.Should().Be("Jansen");
        sut.PhoneNumber.Should().Be("0612345678");
        sut.Email.Should().Be("jan@example.com");
        sut.EmailStatus.Should().Be(Texts.EmailConfirmed);
        sut.TwoFactorStatus.Should().Be(Texts.On);
        sut.RolesText.Should().Be("User, Kiosk");
        sut.IsDirty.Should().BeFalse();
        sut.SaveCommand.CanExecute(null).Should().BeFalse();
    }

    [TestMethod]
    public async Task LoadAsync_TwoFactorFails_LeavesItsStatusEmpty()
    {
        // Arrange
        _api.GetTwoFactorStatusAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(System.Net.HttpStatusCode.InternalServerError, "x"));
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.TwoFactorStatus.Should().BeEmpty();
        sut.Name.Should().Be("Jan");
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    public async Task LoadAsync_UserFails_ShowsAnError()
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.LoadFailed);
    }

    [TestMethod]
    public async Task LoadAsync_WhileEditing_KeepsTheEdits()
    {
        // Arrange
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.Name = "Johannes";

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.Name.Should().Be("Johannes");
        sut.IsDirty.Should().BeTrue();
    }

    [TestMethod]
    public async Task SaveCommand_SendsTrimmedFieldsAndEmptyAsUnchanged()
    {
        // Arrange
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.Name = "  Johannes ";
        sut.PhoneNumber = "";

        // Act
        sut.SaveCommand.CanExecute(null).Should().BeTrue();
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).UpdateMeAsync(new SelfUpdate("Johannes", "Jansen", null), Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync(Texts.SettingsSaved);
        sut.IsSaving.Should().BeFalse();
        // Shows what the server stored afterwards (it kept the phone number).
        sut.PhoneNumber.Should().Be("0612345678");
        sut.IsDirty.Should().BeFalse();
    }

    [TestMethod]
    public async Task SaveCommand_Fails_ShowsAnErrorAndKeepsTheEdits()
    {
        // Arrange
        _api.UpdateMeAsync(Arg.Any<SelfUpdate>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);
        sut.Surname = "de Vries";

        // Act
        await sut.SaveCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.SettingsSaveFailed);
        sut.Surname.Should().Be("de Vries");
        sut.IsDirty.Should().BeTrue();
    }

    [TestMethod]
    public void SetThemeCommand_StoresAndApplies()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        sut.SetThemeCommand.Execute(ThemeMode.Dark);

        // Assert
        sut.IsDark.Should().BeTrue();
        sut.IsAuto.Should().BeFalse();
        sut.IsLight.Should().BeFalse();
        _store.Received(1).Set(ThemePreference.StoreKey, "dark");
        _applier.Received(1).Apply(ThemeMode.Dark);
    }

    [TestMethod]
    public void Festive_ShowsTheSwitchInTheSeasonAndRemembersIt()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        sut.FestiveEnabled = false;

        // Assert
        sut.ShowFestive.Should().BeTrue();
        _settings.Values[FestivePreference.EnabledStoreKey].Should().Be("off");
        CreateSut().FestiveEnabled.Should().BeFalse();
    }

    [TestMethod]
    public void Festive_HidesTheSwitchOutsideTheSeason()
    {
        _time.AdjustTime(new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero));

        CreateSut().ShowFestive.Should().BeFalse();
    }

    [TestMethod]
    public void Theme_StartsFromTheStoredMode()
    {
        // Arrange
        _store.Get(ThemePreference.StoreKey).Returns("light");

        // Act & Assert
        CreateSut().IsLight.Should().BeTrue();
    }

    [TestMethod]
    public async Task OpenCommand_OpensTheSettingsTab()
    {
        // Act
        await CreateSut().OpenCommand.ExecuteAsync(SettingsViewModel.SecurityPath);

        // Assert
        await _navigator.Received(1).OpenAsync("settings?tab=security");
    }

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 0)]
    public async Task LogoutCommand_SignsOutOnlyWhenConfirmed(bool confirmed, int signOuts)
    {
        // Arrange
        _dialogs.ConfirmAsync(Texts.Logout, Texts.ConfirmLogout, Texts.Logout, Texts.Cancel).Returns(confirmed);

        // Act
        await CreateSut().LogoutCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(signOuts).SignOutAsync();
    }
}
