using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Core.Security;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// Native settings: name and phone number, colour mode, push per notification type, and the account status. Changing the e-mail
/// address, password, passkeys, 2FA or personal data opens that tab of the SPA's settings page.
/// </summary>
public sealed partial class SettingsViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IUserDialogs dialogs,
    IAppNavigator navigator,
    ThemePreference theme,
    FestivePreference festive,
    PushRegistration push,
    AppLock appLock,
    ILogger<SettingsViewModel> logger) : ObservableObject
{
    public const string SecurityPath = "settings?tab=security";
    public const string TwoFactorPath = "settings?tab=twofactor";
    public const string PersonalDataPath = "settings?tab=personaldata";
    /// <summary>The website's profile tab, where members add their birthday.</summary>
    public const string ProfilePath = "settings?tab=profile";
    public const string AboutPath = "about";

    private (string Name, string Surname, string Phone) _saved = ("", "", "");

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirty))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirty))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string Surname { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirty))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string PhoneNumber { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; set; }

    [ObservableProperty]
    public partial string UserName { get; set; } = "";

    [ObservableProperty]
    public partial string Email { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEmailConfirmed { get; set; }

    [ObservableProperty]
    public partial string EmailStatus { get; set; } = "";

    [ObservableProperty]
    public partial string TwoFactorStatus { get; set; } = "";

    [ObservableProperty]
    public partial string RolesText { get; set; } = "";

    /// <summary>Set by the page (the version comes from MAUI's AppInfo).</summary>
    [ObservableProperty]
    public partial string AppVersion { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAuto), nameof(IsLight), nameof(IsDark))]
    public partial ThemeMode Theme { get; set; } = theme.Mode;

    /// <summary>The Christmas switch only shows in the season (or when the admins turned the look on).</summary>
    public bool ShowFestive => festive.SeasonActive;

    /// <summary>The Christmas look (lights on Kassa, snow on the welcome page and the live display) on this phone.</summary>
    [ObservableProperty]
    public partial bool FestiveEnabled { get; set; } = festive.Enabled;

    partial void OnFestiveEnabledChanged(bool value) => festive.SetEnabled(value);

    /// <summary>The app lock switch only shows on a phone with a screen lock (or while the lock is on).</summary>
    [ObservableProperty]
    public partial bool ShowAppLock { get; set; } = appLock.IsEnabled;

    /// <summary>"App vergrendelen": Face ID, a fingerprint or the phone's code on start and after 5 minutes away.</summary>
    [ObservableProperty]
    public partial bool AppLockEnabled { get; set; } = appLock.IsEnabled;

    private bool _applyingAppLock;

    partial void OnAppLockEnabledChanged(bool value)
    {
        if (!_applyingAppLock)
        {
            _ = SetAppLockAsync(value);
        }
    }

    /// <summary>Turning it on checks the phone first; when that fails the switch goes back.</summary>
    public async Task SetAppLockAsync(bool enabled)
    {
        if (await appLock.SetEnabledAsync(enabled, Texts.AppLockConfirmReason))
        {
            return;
        }
        _applyingAppLock = true;
        AppLockEnabled = appLock.IsEnabled;
        _applyingAppLock = false;
        await dialogs.AlertAsync(Texts.AppLockTitle, Texts.AppLockNotTurnedOn);
    }

    private async Task LoadAppLockAsync()
    {
        ShowAppLock = appLock.IsEnabled || await appLock.IsAvailableAsync();
    }

    public bool IsAuto => Theme == ThemeMode.Auto;
    public bool IsLight => Theme == ThemeMode.Light;
    public bool IsDark => Theme == ThemeMode.Dark;

    /// <summary>A switch per notification type; empty until loaded (or when loading failed).</summary>
    public ObservableCollection<NotificationToggleViewModel> NotificationToggles { get; } = [];

    /// <summary>Whether this phone lets the app show notifications; null until checked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PushStatus), nameof(PushAllowed), nameof(PushIcon), nameof(PushActionText), nameof(HasPushStatus))]
    public partial PushPermission? Permission { get; set; }

    public bool HasPushStatus => Permission is not null;

    public bool PushAllowed => Permission == PushPermission.Allowed;

    public string PushIcon => PushAllowed ? Icons.Bell : Icons.BellOff;

    /// <summary>The permission check shown above the switches.</summary>
    public string PushStatus => Permission switch
    {
        PushPermission.Allowed => Texts.PushAllowed,
        PushPermission.Blocked => Texts.PushBlocked,
        PushPermission.NotAsked => Texts.PushNotAsked,
        _ => ""
    };

    /// <summary>Asks for permission while that hasn't happened, else opens the phone's notification settings.</summary>
    public string PushActionText => Permission == PushPermission.NotAsked ? Texts.PushAllow : Texts.PushOpenSettings;

    /// <summary>This build can't get a push token (an Android build without Firebase), so pushes won't arrive.</summary>
    [ObservableProperty]
    public partial bool PushUnavailable { get; set; }

    public bool IsDirty =>
        Normalize(Name) != _saved.Name || Normalize(Surname) != _saved.Surname || Normalize(PhoneNumber) != _saved.Phone;

    [RelayCommand]
    public async Task LoadAsync()
    {
        try
        {
            if (currentUser.User is { } cached)
            {
                Apply(cached);
            }
            var twoFactorTask = LoadTwoFactorAsync();
            var pushTask = LoadPushAsync();
            var appLockTask = LoadAppLockAsync();
            Apply(await currentUser.RefreshAsync());
            await Task.WhenAll(twoFactorTask, pushTask, appLockTask);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Loading settings failed");
            await dialogs.AlertAsync(Texts.Error, Texts.LoadFailed);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private bool CanSave() => IsDirty && !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        IsSaving = true;
        try
        {
            // Like the SPA: an empty field is sent as null, which leaves it unchanged.
            await api.UpdateMeAsync(new SelfUpdate(NullIfEmpty(Name), NullIfEmpty(Surname), NullIfEmpty(PhoneNumber)));
            Apply(await currentUser.RefreshAsync(), overwriteEdits: true);
            await dialogs.ToastAsync(Texts.SettingsSaved);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Saving settings failed");
            await dialogs.AlertAsync(Texts.Error, Texts.SettingsSaveFailed);
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void SetTheme(ThemeMode mode)
    {
        Theme = mode;
        theme.Set(mode);
    }

    [RelayCommand]
    private Task OpenAsync(string path) => navigator.OpenAsync(path);

    [RelayCommand]
    private async Task PushActionAsync()
    {
        if (Permission != PushPermission.NotAsked)
        {
            push.OpenSystemSettings();
            return;
        }
        // Asks, and registers the token when allowed.
        await push.RegisterAsync();
        await RefreshPermissionAsync();
    }

    /// <summary>Re-checks the permission; the page calls it when the app comes back from the system settings.</summary>
    public async Task RefreshPermissionAsync()
    {
        var before = Permission;
        PushUnavailable = !push.IsAvailable;
        try
        {
            Permission = await push.GetPermissionAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Checking the notification permission failed");
            return;
        }
        // Turned on in the system settings: the token can be registered now.
        if (before is PushPermission.Blocked && Permission == PushPermission.Allowed)
        {
            await push.RegisterAsync();
        }
    }

    /// <summary>Loads the switches and whether pushes can arrive. Failures leave the switches out.</summary>
    public async Task LoadPushAsync()
    {
        await RefreshPermissionAsync();

        try
        {
            var preferences = await api.GetNotificationPreferencesAsync();
            ApplyPreferences(preferences);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Loading the notification preferences failed");
        }
    }

    private void ApplyPreferences(IReadOnlyList<NotificationPreference> preferences)
    {
        // Keep the switch objects when the types are the same, so a reload doesn't rebuild the list.
        if (NotificationToggles.Select(t => t.Type).SequenceEqual(preferences.Select(p => p.Type)))
        {
            for (var i = 0; i < preferences.Count; i++)
            {
                NotificationToggles[i].Reset(preferences[i].PushEnabled);
            }
            return;
        }
        NotificationToggles.Clear();
        foreach (var preference in preferences)
        {
            NotificationToggles.Add(new NotificationToggleViewModel(preference.Type, preference.PushEnabled, SavePreferenceAsync));
        }
    }

    private async Task SavePreferenceAsync(NotificationToggleViewModel toggle, bool pushEnabled)
    {
        toggle.IsSaving = true;
        try
        {
            await api.UpdateNotificationPreferencesAsync([new NotificationPreference(toggle.Type, pushEnabled)]);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Saving the notification preference failed");
            toggle.Reset(!pushEnabled);
            await dialogs.ToastAsync(Texts.PushSaveFailed);
        }
        finally
        {
            toggle.IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (await dialogs.ConfirmAsync(Texts.Logout, Texts.ConfirmLogout, Texts.Logout, Texts.Cancel))
        {
            await navigator.SignOutAsync();
        }
    }

    private async Task LoadTwoFactorAsync()
    {
        try
        {
            var status = await api.GetTwoFactorStatusAsync();
            TwoFactorStatus = status.IsTwoFactorEnabled ? Texts.On : Texts.Off;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // Only a status label: leave it empty.
            logger.LogWarning(ex, "Loading the 2FA status failed");
        }
    }

    /// <param name="overwriteEdits">After saving: show what the server stored. Otherwise unsaved typing is kept.</param>
    private void Apply(CurrentUser user, bool overwriteEdits = false)
    {
        var keepEdits = IsDirty && !overwriteEdits;
        _saved = (Normalize(user.Name), Normalize(user.Surname), Normalize(user.PhoneNumber));
        if (!keepEdits)
        {
            Name = _saved.Name;
            Surname = _saved.Surname;
            PhoneNumber = _saved.Phone;
        }
        OnPropertyChanged(nameof(IsDirty));
        SaveCommand.NotifyCanExecuteChanged();
        UserName = user.UserName;
        Email = user.Email ?? "";
        IsEmailConfirmed = user.EmailConfirmed;
        EmailStatus = user.EmailConfirmed ? Texts.EmailConfirmed : Texts.EmailUnconfirmed;
        RolesText = user.Roles.Count == 0 ? Texts.NoRoles : string.Join(", ", user.Roles);
    }

    private static string Normalize(string? value) => value?.Trim() ?? "";

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
