
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Core.Services;

/// <summary>Small key/value store (MAUI Preferences in the app).</summary>
public interface ISettingsStore
{
    string? Get(string key);
    void Set(string key, string value);
    void Remove(string key);
}

/// <summary>Shows the native popups (CommunityToolkit.Maui popups in the app).</summary>
public interface IPopupPresenter
{
    Task ShowAchievementsAsync(IReadOnlyList<AchievementEntry> entries);
    Task ShowWhatsNewAsync(string html);
}

/// <summary>Navigation that view models trigger.</summary>
public interface IAppNavigator
{
    /// <summary>
    /// Opens an SPA route (a menu entry, a notification link): natively when <see cref="Navigation.NativeRoutes"/>
    /// knows it, otherwise in the WebView.
    /// </summary>
    Task OpenAsync(string path);

    /// <summary>Opens an SPA route (e.g. <c>/settings</c>) in the "Meer" WebView tab.</summary>
    Task OpenWebAsync(string path);

    /// <summary>Opens the native settings page on top of the current tab.</summary>
    Task OpenSettingsAsync();

    /// <summary>Switches to the "Profiel" tab.</summary>
    Task OpenProfileAsync();

    /// <summary>Closes the page on top of the current tab (e.g. after deleting what it showed).</summary>
    Task CloseAsync();

    /// <summary>Signs out locally and shows the login page.</summary>
    Task SignOutAsync();

    /// <summary>
    /// Shows the live display full screen as a kiosk's screensaver, until someone taps it. Completes when it
    /// closes; does nothing while one is already showing.
    /// </summary>
    Task ShowScreensaverAsync();

    /// <summary>
    /// Admins: shows the top-up sheet for a member. Completes when it closes: true when a top-up was booked
    /// (so the caller refreshes the saldo it shows).
    /// </summary>
    Task<bool> ShowTopUpAsync(TopUpTarget target);
}

/// <summary>Haptic feedback; does nothing where the device has none.</summary>
public interface IHaptics
{
    /// <summary>A light tick: something was selected or toggled.</summary>
    void Selection();

    /// <summary>An action succeeded (an order was placed).</summary>
    void Success();

    /// <summary>An action failed.</summary>
    void Error();
}

public interface IUserDialogs
{
    Task ToastAsync(string message);
    Task AlertAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
    /// <summary>An action sheet; returns the chosen button's text, or null when cancelled.</summary>
    Task<string?> ActionSheetAsync(string? title, string cancel, string? destruction, params string[] buttons);
    /// <summary>Asks for a line of text; returns null when cancelled.</summary>
    Task<string?> PromptAsync(string title, string message, string accept, string cancel, string placeholder, int maxLength);
}

/// <summary>The system share sheet (MAUI Share in the app).</summary>
public interface IShareService
{
    Task ShareAsync(string title, string text, Uri url);

    /// <summary>Writes a file into the app's cache through <paramref name="write"/>, then offers it in the share sheet (save, AirDrop, WhatsApp...).</summary>
    Task ShareFileAsync(string title, string fileName, string contentType, Func<Stream, Task> write);
}

/// <summary>The system clipboard (MAUI Clipboard in the app).</summary>
public interface IClipboardService
{
    Task SetTextAsync(string text);
}

/// <summary>Opens a URL outside the app (browser, Google Maps, mail).</summary>
public interface IExternalLauncher
{
    Task OpenAsync(Uri url);
}

/// <summary>A place to show on a map: its coordinates and the name to label it with.</summary>
public sealed record MapPlace(double Latitude, double Longitude, string? Name);

/// <summary>
/// Maps on the phone: whether a page can show a map of its own (MapKit on iOS; Google Maps on Android, which
/// needs a Maps SDK key in the build), and the phone's maps app (Apple Maps on iOS, the chosen maps app on Android).
/// </summary>
public interface IMapsApp
{
    bool CanShowMap { get; }

    /// <summary>Shows the place in the maps app, or directions to it; false when no maps app could open it (never throws).</summary>
    Task<bool> OpenAsync(MapPlace place, bool directions);
}

public sealed record PickedPhoto(string FileName, string ContentType, byte[] Content);

public interface IPhotoPicker
{
    /// <summary>Returns null when the user cancels.</summary>
    Task<PickedPhoto?> PickAsync();
}

/// <summary>Whether the device has a network connection (MAUI Connectivity in the app).</summary>
/// <remarks>Not named IConnectivity: MAUI has one, and the app uses both.</remarks>
public interface INetworkStatus
{
    /// <summary>
    /// False when the device has no network at all. True doesn't promise that the API can be reached (a Wi-Fi
    /// without internet looks connected).
    /// </summary>
    bool IsOnline { get; }

    /// <summary>The connection changed. May be raised on any thread.</summary>
    event EventHandler? Changed;
}
