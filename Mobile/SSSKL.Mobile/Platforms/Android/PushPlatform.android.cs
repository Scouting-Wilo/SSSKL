using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;
using Firebase;
using Firebase.Messaging;
using Microsoft.Extensions.Logging;
using MauiPlatform = Microsoft.Maui.ApplicationModel.Platform;
using Task = System.Threading.Tasks.Task;

namespace SSSKL.Mobile.Services;

/// <summary>
/// Android: Firebase Cloud Messaging. Available only when the build had a google-services.json
/// (Platforms/Android/google-services.json), which configures Firebase; without it the app runs without push.
/// </summary>
public sealed partial class PushPlatform
{
    private static readonly Lazy<bool> FirebaseReady = new(InitializeFirebase);

    public string Platform => "Android";

    public bool IsAvailable => FirebaseReady.Value;

    public async Task<bool> RequestPermissionAsync()
    {
        EnsureChannel();
        // Android 13+ asks (until the user refused twice); older versions allow notifications unless the user
        // turned them off in the settings.
        if (OperatingSystem.IsAndroidVersionAtLeast(33) && !await AreNotificationsAllowedAsync())
        {
            await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.PostNotifications>);
        }
        return await AreNotificationsAllowedAsync();
    }

    public Task<string?> GetTokenAsync(CancellationToken cancellationToken = default) =>
        IsAvailable ? GetFirebaseTokenAsync(cancellationToken) : Task.FromResult<string?>(null);

    public Task<bool> AreNotificationsAllowedAsync() =>
        Task.FromResult(NotificationManagerCompat.From(MauiPlatform.AppContext)?.AreNotificationsEnabled() ?? false);

    /// <summary>The app's notification settings (Android 8+), else its app info page.</summary>
    public void OpenSystemSettings()
    {
        var context = MauiPlatform.AppContext;
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            AppInfo.Current.ShowSettingsUI();
            return;
        }
        var intent = new Intent(Android.Provider.Settings.ActionAppNotificationSettings);
        intent.PutExtra(Android.Provider.Settings.ExtraAppPackage, context.PackageName);
        intent.AddFlags(ActivityFlags.NewTask);
        context.StartActivity(intent);
    }

    private static bool InitializeFirebase()
    {
        try
        {
            var context = MauiPlatform.AppContext;
            // FirebaseInitProvider has done this when google-services.json was there; InitializeApp returns null without it.
            return FirebaseApp.GetApps(context).Count > 0 || FirebaseApp.InitializeApp(context) is not null;
        }
        catch (Exception ex)
        {
            Log("Firebase could not be initialised; push is off", ex);
            return false;
        }
    }

    private static async Task<string?> GetFirebaseTokenAsync(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        // The binding marks GetToken (and OnNewToken below) deprecated, but they are FCM's current API: there is no replacement.
#pragma warning disable CS0618
        FirebaseMessaging.Instance.GetToken().AddOnCompleteListener(new TokenListener(completion));
#pragma warning restore CS0618
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
        return await completion.Task;
    }

    /// <summary>The channel the API's pushes go to (Android 8+ shows nothing without one).</summary>
    internal static void EnsureChannel()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            return;
        }
        var manager = (NotificationManager?)MauiPlatform.AppContext.GetSystemService(Context.NotificationService);
        if (manager?.GetNotificationChannel(ChannelId) is not null)
        {
            return;
        }
        var channel = new NotificationChannel(ChannelId, "Meldingen", NotificationImportance.High)
        {
            Description = "Bestellingen, saldo, evenementen, reacties en meer"
        };
        manager?.CreateNotificationChannel(channel);
    }

    /// <summary>Shows a push that arrived while the app was open (FCM only shows them itself in the background).</summary>
    internal static void ShowForegroundNotification(string? title, string? body, string? url)
    {
        var context = MauiPlatform.AppContext;
        EnsureChannel();
        var notifications = NotificationManagerCompat.From(context);
        if (notifications?.AreNotificationsEnabled() != true)
        {
            return;
        }

        var intent = new Intent(context, typeof(MainActivity));
        intent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        if (!string.IsNullOrEmpty(url))
        {
            intent.PutExtra(UrlKey, url);
        }
        var requestCode = System.Environment.TickCount;
        var pending = PendingIntent.GetActivity(context, requestCode, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);

        var builder = new NotificationCompat.Builder(context, ChannelId);
        builder.SetSmallIcon(Resource.Drawable.ic_stat_notification);
        builder.SetContentTitle(title);
        builder.SetContentText(body);
        builder.SetStyle(new NotificationCompat.BigTextStyle().BigText(body));
        builder.SetAutoCancel(true);
        builder.SetPriority(NotificationCompat.PriorityHigh);
        builder.SetContentIntent(pending);
        if (builder.Build() is { } notification)
        {
            notifications.Notify(requestCode, notification);
        }
    }

    /// <summary>The route of a tapped push: FCM puts the data payload in the launch intent's extras.</summary>
    internal static void HandleIntent(Intent? intent)
    {
        var url = intent?.GetStringExtra(UrlKey);
        if (!string.IsNullOrEmpty(url))
        {
            // Handled once: a configuration change re-delivers the same intent.
            intent!.RemoveExtra(UrlKey);
            Events?.ReportOpened(url);
        }
    }

    private static void Log(string message, Exception ex) =>
        IPlatformApplication.Current?.Services.GetService<ILogger<PushPlatform>>()?.LogWarning(ex, "{Message}", message);

    private sealed class TokenListener(TaskCompletionSource<string?> completion) : Java.Lang.Object, Android.Gms.Tasks.IOnCompleteListener
    {
        public void OnComplete(Android.Gms.Tasks.Task task)
        {
            if (task.IsSuccessful)
            {
                completion.TrySetResult(task.Result?.ToString());
            }
            else
            {
                Log("Getting the FCM token failed", (System.Exception?)task.Exception ?? new InvalidOperationException("No FCM token"));
                completion.TrySetResult(null);
            }
        }
    }
}

/// <summary>Receives FCM's new tokens and the pushes that arrive while the app is in the foreground.</summary>
[Service(Exported = false)]
[IntentFilter(new[] { "com.google.firebase.MESSAGING_EVENT" })]
public class SssklFirebaseMessagingService : FirebaseMessagingService
{
#pragma warning disable CS0618, CS0672 // Deprecated only in the binding: FCM's current way to hear about new tokens.
    public override void OnNewToken(string token)
    {
        base.OnNewToken(token);
        PushPlatform.OnTokenChanged(token);
    }
#pragma warning restore CS0618, CS0672

    public override void OnMessageReceived(RemoteMessage message)
    {
        base.OnMessageReceived(message);
        var notification = message.GetNotification();
        message.Data.TryGetValue(PushPlatform.UrlKey, out var url);
        PushPlatform.ShowForegroundNotification(notification?.Title, notification?.Body, url);
        PushPlatform.Events?.ReportReceived();
    }
}
