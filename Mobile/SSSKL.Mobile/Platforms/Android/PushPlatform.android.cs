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

    public async Task<string?> RegisterAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return null;
        }
        EnsureChannel();
        // Android 13+ asks; older versions allow notifications unless the user turned them off.
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            var status = await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.PostNotifications>);
            if (status != PermissionStatus.Granted)
            {
                return null;
            }
        }
        return await GetTokenAsync(cancellationToken);
    }

    public Task<bool> AreNotificationsAllowedAsync() =>
        Task.FromResult(NotificationManagerCompat.From(MauiPlatform.AppContext).AreNotificationsEnabled());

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

    private static async Task<string?> GetTokenAsync(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        FirebaseMessaging.Instance.GetToken().AddOnCompleteListener(new TokenListener(completion));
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
        if (!NotificationManagerCompat.From(context).AreNotificationsEnabled())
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

        var notification = new NotificationCompat.Builder(context, ChannelId)
            .SetSmallIcon(Resource.Drawable.ic_stat_notification)
            .SetContentTitle(title)
            .SetContentText(body)
            .SetStyle(new NotificationCompat.BigTextStyle().BigText(body))
            .SetAutoCancel(true)
            .SetPriority(NotificationCompat.PriorityHigh)
            .SetContentIntent(pending)
            .Build();
        NotificationManagerCompat.From(context).Notify(requestCode, notification);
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
    public override void OnNewToken(string token)
    {
        base.OnNewToken(token);
        PushPlatform.OnTokenChanged(token);
    }

    public override void OnMessageReceived(RemoteMessage message)
    {
        base.OnMessageReceived(message);
        var notification = message.GetNotification();
        message.Data.TryGetValue(PushPlatform.UrlKey, out var url);
        PushPlatform.ShowForegroundNotification(notification?.Title, notification?.Body, url);
        PushPlatform.Events?.ReportReceived();
    }
}
