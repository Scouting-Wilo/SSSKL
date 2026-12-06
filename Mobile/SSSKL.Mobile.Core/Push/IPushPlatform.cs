namespace SSSKL.Mobile.Core.Push;

/// <summary>The device's push service: FCM on Android, APNs on iOS (implemented by the app).</summary>
public interface IPushPlatform
{
    /// <summary>The API's name for the platform: "Android" or "Ios".</summary>
    string Platform { get; }

    /// <summary>
    /// False when this build can't receive push: an Android build without google-services.json, or an iOS
    /// build without the push entitlement (while the Apple Developer account isn't there).
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Asks for permission to show notifications (once; the system remembers the answer) and returns the
    /// device's push token, or null when it was refused or the push service couldn't be reached.
    /// </summary>
    Task<string?> RegisterAsync(CancellationToken cancellationToken = default);

    /// <summary>Whether the user allows the app's notifications in the system settings.</summary>
    Task<bool> AreNotificationsAllowedAsync();

    /// <summary>Opens the app's page in the system settings, where notifications can be turned on.</summary>
    void OpenSystemSettings();

    /// <summary>The push service replaced the token (it can rotate at any time).</summary>
    event EventHandler<string>? TokenChanged;
}
