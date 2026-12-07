namespace SSSKL.Mobile.Core.Push;

/// <summary>The device's push service: FCM on Android, APNs on iOS (implemented by the app).</summary>
public interface IPushPlatform
{
    /// <summary>The API's name for the platform: "Android" or "Ios".</summary>
    string Platform { get; }

    /// <summary>
    /// False when this build can't get a push token: an Android build without google-services.json. The app still
    /// asks for notification permission, so the question isn't skipped in such builds.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Asks for permission to show notifications (the system shows its question only while it hasn't been
    /// answered) and returns whether notifications are allowed now.
    /// </summary>
    Task<bool> RequestPermissionAsync();

    /// <summary>The device's push token, or null when the push service couldn't be reached. Needs permission first.</summary>
    Task<string?> GetTokenAsync(CancellationToken cancellationToken = default);

    /// <summary>Whether the user allows the app's notifications in the system settings.</summary>
    Task<bool> AreNotificationsAllowedAsync();

    /// <summary>Opens the app's notification settings in the system settings.</summary>
    void OpenSystemSettings();

    /// <summary>The push service replaced the token (it can rotate at any time).</summary>
    event EventHandler<string>? TokenChanged;
}
