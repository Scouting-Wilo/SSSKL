using SSSKL.Mobile.Core.Push;

namespace SSSKL.Mobile.Services;

/// <summary>
/// Core's <see cref="IPushPlatform"/>: Firebase Cloud Messaging on Android (Platforms/Android/PushPlatform.android.cs),
/// APNs on iOS (Platforms/iOS/PushPlatform.ios.cs). Singleton. The platform code raises <see cref="TokenChanged"/>
/// through <see cref="OnTokenChanged"/> and reports taps and foreground pushes to Core's <see cref="PushEvents"/>.
/// </summary>
public sealed partial class PushPlatform : IPushPlatform
{
    /// <summary>The Android notification channel; the API sends to it (FcmPushSender.AndroidChannelId).</summary>
    internal const string ChannelId = "ssskl_default";

    /// <summary>The data key with the SPA route to open when the push is tapped.</summary>
    internal const string UrlKey = "url";

    private static PushPlatform? _current;

    public PushPlatform()
    {
        _current = this;
    }

    public event EventHandler<string>? TokenChanged;

    public void OpenSystemSettings() => AppInfo.Current.ShowSettingsUI();

    /// <summary>Called by the platform's push service when it hands out a new token.</summary>
    internal static void OnTokenChanged(string token)
    {
        if (!string.IsNullOrEmpty(token))
        {
            _current?.TokenChanged?.Invoke(_current, token);
        }
    }

    /// <summary>Core's push events, once the app's services exist (null very early in a cold start).</summary>
    internal static PushEvents? Events => IPlatformApplication.Current?.Services.GetService<PushEvents>();
}
