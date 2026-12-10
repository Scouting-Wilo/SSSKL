using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using SSSKL.Mobile.Services;

namespace SSSKL.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
// App Links: links to these pages of the site open in the app (Core's Navigation/AppLinks.HandledPrefixes and
// SharedEventPrefix;
// the site vouches for the app in /.well-known/assetlinks.json with handle_all_urls).
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable], AutoVerify = true,
    DataScheme = "https", DataHost = "ssskl.scoutingwilo.nl",
    DataPathPrefixes = ["/events", "/quotes", "/achievements", "/leaderboard", "/stats", "/notifications", "/pos", "/orders/personal", "/share/events/", "/api/share/events/"])]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SystemBars.Apply(this);
        // Started by tapping a push: open its link once signed in.
        PushPlatform.HandleIntent(Intent);
        if (Microsoft.Maui.Controls.Application.Current is { } app)
        {
            // Also fires when the colour mode is picked in the app (UserAppTheme), not only by the system.
            app.RequestedThemeChanged += OnThemeChanged;
        }
    }

    /// <summary>A push was tapped while the app was running (SingleTop: the same activity gets the intent).</summary>
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        PushPlatform.HandleIntent(intent);
    }

    protected override void OnDestroy()
    {
        if (Microsoft.Maui.Controls.Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
        }
        base.OnDestroy();
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        SystemBars.Apply(this);
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => RunOnUiThread(() => SystemBars.Apply(this));
}
