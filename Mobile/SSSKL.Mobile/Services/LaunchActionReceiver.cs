#if ANDROID
using Android.Content;
#elif IOS
using Foundation;
using UIKit;
#endif

namespace SSSKL.Mobile.Services;

/// <summary>
/// Hands the app icon's quick actions (Services/QuickActionPlatform) and taps on the home-screen widget
/// (Platforms/Android/SaldoWidgetProvider, iOS: Mobile/SSSKL.Mobile.Widget) to <see cref="AppNavigator.OpenLaunchAction"/>. Wired up in MauiProgram's
/// lifecycle events. Both carry the SPA route to open; Core's LaunchActions only accepts native pages.
/// </summary>
public static class LaunchActionReceiver
{
#if ANDROID
    /// <summary>The intent action of the shortcuts and the widget (explicit intents to MainActivity).</summary>
    public const string ActionOpen = "nl.scoutingwilo.ssskl.action.OPEN";

    /// <summary>The intent extra with the route; none: just open the app.</summary>
    public const string ExtraPath = "path";

    /// <summary>
    /// An intent that brings the app to the front (the running activity gets it in OnNewIntent) and opens
    /// <paramref name="path"/>, or just opens the app when it is null.
    /// </summary>
    public static Intent OpenIntent(Context context, string? path)
    {
        var intent = new Intent(context, typeof(MainActivity));
        intent.SetAction(ActionOpen);
        intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        if (path is not null)
        {
            intent.PutExtra(ExtraPath, path);
        }
        return intent;
    }

    /// <summary>A launch or a new intent of MainActivity.</summary>
    /// <param name="restored">
    /// OnCreate after the system recreated the activity (its old intent comes back): already handled.
    /// </param>
    public static void Receive(Intent? intent, bool restored = false)
    {
        if (restored || intent?.Action != ActionOpen || (intent.Flags & ActivityFlags.LaunchedFromHistory) != 0)
        {
            return;
        }
        var path = intent.GetStringExtra(ExtraPath);
        // Handled once, also when the activity reads its intent again.
        intent.RemoveExtra(ExtraPath);
        if (!string.IsNullOrEmpty(path))
        {
            Open(path);
        }
    }
#elif IOS
    /// <summary>The type of the app's quick actions (UIApplicationShortcutItem); the route is in the user info.</summary>
    public const string ShortcutType = "nl.scoutingwilo.ssskl.open";

    public const string PathKey = "path";

    /// <summary>A quick action chosen on the app icon (MauiUISceneDelegate also delivers the one that started the app).</summary>
    /// <returns>Whether it was one of the app's quick actions.</returns>
    public static bool Receive(UIApplicationShortcutItem? item)
    {
        if (item?.Type != ShortcutType || item.UserInfo?.ObjectForKey(new NSString(PathKey))?.ToString() is not { Length: > 0 } path)
        {
            return false;
        }
        Open(path);
        return true;
    }

    /// <summary>
    /// A URL the app was opened with: a tap on the home-screen widget opens <c>nl.scoutingwilo.ssskl://open?path=…</c>
    /// (Core's <c>LaunchActions.PathFromUrl</c>).
    /// </summary>
    /// <returns>Whether it was one of the app's own URLs.</returns>
    public static bool Receive(NSUrl? url)
    {
        if (url?.AbsoluteString is not { } text || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || Core.Navigation.LaunchActions.PathFromUrl(uri) is not { } path)
        {
            return false;
        }
        // No route: the app just opens.
        if (path.Length > 0)
        {
            Open(path);
        }
        return true;
    }
#endif

    private static void Open(string path) =>
        IPlatformApplication.Current?.Services.GetService<AppNavigator>()?.OpenLaunchAction(path);
}
