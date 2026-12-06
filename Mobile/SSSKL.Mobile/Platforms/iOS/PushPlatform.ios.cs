using System.Reflection;
using Foundation;
using Microsoft.Extensions.Logging;
using UIKit;
using UserNotifications;

namespace SSSKL.Mobile.Services;

/// <summary>
/// iOS: APNs. Off unless the app was built with -p:SssklIosPush=true, which adds the aps-environment entitlement
/// (needs an Apple Developer account with the Push Notifications capability on the App ID); without it
/// registration can only fail, so the app doesn't ask for permission.
/// </summary>
public sealed partial class PushPlatform
{
    private static readonly TimeSpan RegistrationTimeout = TimeSpan.FromSeconds(20);
    private static TaskCompletionSource<string?>? _registration;
    private static string? _lastToken;

    private static readonly bool PushEnabledInBuild = typeof(PushPlatform).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Any(m => m.Key == "SssklIosPush" && string.Equals(m.Value, "true", StringComparison.OrdinalIgnoreCase));

    public string Platform => "Ios";

    public bool IsAvailable => PushEnabledInBuild;

    public async Task<string?> RegisterAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return null;
        }
        var (granted, _) = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(
            UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound | UNAuthorizationOptions.Badge);
        if (!granted)
        {
            return null;
        }

        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Exchange(ref _registration, completion)?.TrySetResult(null);
        await MainThread.InvokeOnMainThreadAsync(UIApplication.SharedApplication.RegisterForRemoteNotifications);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RegistrationTimeout);
        await using var registration = timeout.Token.Register(() => completion.TrySetResult(null));
        return await completion.Task;
    }

    public async Task<bool> AreNotificationsAllowedAsync()
    {
        var settings = await UNUserNotificationCenter.Current.GetNotificationSettingsAsync();
        // NotDetermined: not asked yet; the app asks at the next start.
        return settings.AuthorizationStatus is not UNAuthorizationStatus.Denied;
    }

    /// <summary>From AppDelegate: APNs handed out the device token.</summary>
    internal static void OnRegistered(NSData deviceToken)
    {
        var token = Convert.ToHexString(deviceToken.ToArray()).ToLowerInvariant();
        var waiting = Interlocked.Exchange(ref _registration, null);
        waiting?.TrySetResult(token);
        // A different token than last time without anyone waiting: APNs rotated it.
        if (waiting is null && _lastToken is not null && _lastToken != token)
        {
            OnTokenChanged(token);
        }
        _lastToken = token;
    }

    /// <summary>From AppDelegate: no token (no entitlement, no network, simulator without APNs).</summary>
    internal static void OnRegistrationFailed(NSError error)
    {
        IPlatformApplication.Current?.Services.GetService<ILogger<PushPlatform>>()
            ?.LogWarning("Registering for remote notifications failed: {Error}", error.LocalizedDescription);
        Interlocked.Exchange(ref _registration, null)?.TrySetResult(null);
    }

    /// <summary>Set as the notification centre's delegate at launch, so taps that start the app aren't lost.</summary>
    internal sealed class NotificationDelegate : UNUserNotificationCenterDelegate
    {
        /// <summary>A push while the app is open: show it anyway, and refresh the badge.</summary>
        public override void WillPresentNotification(UNUserNotificationCenter center, UNNotification notification,
            Action<UNNotificationPresentationOptions> completionHandler)
        {
            Events?.ReportReceived();
            completionHandler(UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.List |
                              UNNotificationPresentationOptions.Sound);
        }

        public override void DidReceiveNotificationResponse(UNUserNotificationCenter center, UNNotificationResponse response,
            Action completionHandler)
        {
            var userInfo = response.Notification.Request.Content.UserInfo;
            if (userInfo.TryGetValue(new NSString(UrlKey), out var value) && value is NSString url)
            {
                Events?.ReportOpened(url.ToString());
            }
            completionHandler();
        }
    }
}
