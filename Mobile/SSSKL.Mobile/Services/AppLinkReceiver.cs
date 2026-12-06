#if IOS
using Foundation;
#endif

namespace SSSKL.Mobile.Services;

/// <summary>
/// Hands the universal links (iOS) and App Links (Android) that open the app to <see cref="AppNavigator"/>.
/// Wired up in MauiProgram's lifecycle events.
/// </summary>
public static class AppLinkReceiver
{
#if ANDROID
    /// <summary>A launch or a new intent of MainActivity (ACTION_VIEW with the link as data).</summary>
    public static void Receive(Android.Content.Intent? intent)
    {
        if (intent?.Action == Android.Content.Intent.ActionView && intent.DataString is { } url)
        {
            Receive(url);
        }
    }
#elif IOS
    /// <summary>A universal link arrives as a browsing-web user activity.</summary>
    public static bool Receive(NSUserActivity? activity)
    {
        if (activity?.ActivityType != NSUserActivityType.BrowsingWeb || activity.WebPageUrl?.AbsoluteString is not { } url)
        {
            return false;
        }
        Receive(url);
        return true;
    }
#endif

    private static void Receive(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var link)
            && IPlatformApplication.Current?.Services.GetService<AppNavigator>() is { } navigator)
        {
            navigator.OpenAppLink(link);
        }
    }
}
