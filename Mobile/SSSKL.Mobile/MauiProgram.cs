using System.Reflection;
using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using SSSKL.Mobile.Controls;
using SSSKL.Mobile.Core.Auth;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Core.Security;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Core;
using SSSKL.Mobile.Infrastructure;
using SSSKL.Mobile.Infrastructure.Offline;
using SSSKL.Mobile.Presentation;
using SSSKL.Mobile.Services;
using SSSKL.Mobile.Views;

namespace SSSKL.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            // Event maps (Controls/PlaceMapView).
            .UseMauiMaps()
            // Tapping the open tab again goes back to its root page (Controls/TabReselect).
            .ConfigureMauiHandlers(handlers => handlers.AddHandler<Shell, SssklShellRenderer>())
            // Universal links / App Links to the site open the matching page (Core's Navigation/AppLinks), and so do
            // the app icon's quick actions and taps on the home-screen widget (Core's Navigation/LaunchActions).
            .ConfigureLifecycleEvents(events =>
            {
#if ANDROID
                events.AddAndroid(android => android
                    .OnCreate((activity, savedInstanceState) =>
                    {
                        AppLinkReceiver.Receive(activity.Intent);
                        LaunchActionReceiver.Receive(activity.Intent, restored: savedInstanceState is not null);
                    })
                    .OnNewIntent((_, intent) =>
                    {
                        AppLinkReceiver.Receive(intent);
                        LaunchActionReceiver.Receive(intent);
                    }));
#elif IOS
                events.AddiOS(ios => ios
                    // A quick action on the app icon; MauiUISceneDelegate also hands over the one that started the app
                    // (once the window is up). Answers whether it was one of ours.
                    .PerformActionForShortcutItem((_, item, completionHandler) => completionHandler(LaunchActionReceiver.Receive(item)))
                    // A cold start: the link (or the widget's URL) comes with the scene's connection options.
                    .SceneWillConnect((_, _, options) =>
                    {
                        foreach (var activity in options.UserActivities)
                        {
                            if (activity is Foundation.NSUserActivity userActivity)
                            {
                                AppLinkReceiver.Receive(userActivity);
                            }
                        }
                        // Null (not empty) when the app wasn't opened with a URL.
                        foreach (var context in options.UrlContexts ?? [])
                        {
                            if (context is UIKit.UIOpenUrlContext urlContext)
                            {
                                LaunchActionReceiver.Receive(urlContext.Url);
                            }
                        }
                    })
                    .SceneContinueUserActivity((_, activity) => AppLinkReceiver.Receive(activity))
                    // A tap on the home-screen widget while the app runs (nl.scoutingwilo.ssskl://open?path=…).
                    // Answers whether it was one of the app's own URLs.
                    .SceneOpenUrl((_, contexts) =>
                    {
                        var handled = false;
                        foreach (var context in contexts)
                        {
                            if (context is UIKit.UIOpenUrlContext urlContext)
                            {
                                handled |= LaunchActionReceiver.Receive(urlContext.Url);
                            }
                        }
                        return handled;
                    }));
#endif
            })
            // Crashes, errors and traces to Sentry (project ssskl-mobile). The DSN is a public client key.
            // Also traces the API calls of IHttpClientFactory clients, continuing the trace into ssskl-api.
            .UseSentry(options =>
            {
                // Off on Google Play's pre-launch devices (Firebase Test Lab): its robot's own Material classes
                // crash the app there (NoSuchMethodError in FocusRingDrawable), which says nothing about real
                // devices; Play Console's pre-launch report still lists those crashes. An empty DSN disables the SDK.
                options.Dsn = TestLab.IsRunning()
                    ? string.Empty
                    : "https://4fcc8b9ff3fe7e11684254dcd7ef61a5@o4512437930426368.ingest.de.sentry.io/4512437954936912";
#if DEBUG
                options.Environment = "development";
                options.TracesSampleRate = 1.0;
#else
                options.Environment = "production";
                options.TracesSampleRate = 0.2;
#endif
                // No IP address or device user name; text and page titles stay out of breadcrumbs (defaults).
                options.SendDefaultPii = false;
            });

        Microsoft.Maui.Handlers.WebViewHandler.Mapper.AppendToMapping(nameof(SssklWebView), (handler, view) =>
        {
            if (view is SssklWebView webView)
            {
                WebViewPlatform.Configure(handler, webView);
            }
        });
        // Every finger, not just one, for "Vingeren" (Controls/MultiTouchView).
        Microsoft.Maui.Handlers.GraphicsViewHandler.Mapper.AppendToMapping(nameof(MultiTouchView), (handler, view) =>
        {
            if (view is MultiTouchView multiTouch)
            {
                MultiTouchPlatform.Connect(handler, multiTouch);
            }
        });
        // Lists open with their header in view, not scrolled to the first row (Controls/HeaderAnchor).
        Microsoft.Maui.Controls.Handlers.Items.CollectionViewHandler.Mapper.AppendToMapping(
            ItemsView.ItemsSourceProperty.PropertyName, (_, view) =>
            {
                if (view is CollectionView list)
                {
                    HeaderAnchor.Watch(list);
                }
            });
        // Entries sit in their own rounded boxes (FieldBox style): drop the platform underline / border.
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("Borderless", (handler, _) =>
        {
#if ANDROID
            handler.PlatformView.Background = null;
#elif IOS
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#endif
        });

        var endpoints = CreateEndpoints();
        var services = builder.Services;

        // Onion layers: Core (application layer), Infrastructure (API adapters), Presentation (view models).
        services.AddCore(endpoints);
        services.AddInfrastructure(endpoints);
        services.AddPresentation();

        // Platform adapters for Core's ports.
        services.AddSingleton<ITokenStore, SecureTokenStore>();
        services.AddSingleton<IPasskeyAuthenticator, PasskeyAuthenticator>();
        services.AddSingleton<IPushPlatform, PushPlatform>();
        services.AddSingleton<ISettingsStore, PreferencesSettingsStore>();
        services.AddSingleton<IThemeApplier, ThemeApplier>();
        services.AddSingleton<IPopupPresenter, PopupPresenter>();
        services.AddSingleton<IUserDialogs, UserDialogs>();
        services.AddSingleton<IHaptics, Haptics>();
        services.AddSingleton<IPhotoPicker, MediaPhotoPicker>();
        services.AddSingleton<IShareService, ShareService>();
        services.AddSingleton<IExternalLauncher, ExternalLauncher>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IMapsApp, MapsApp>();
        services.AddSingleton<IDeviceAuthenticator, DeviceAuthenticator>();
        services.AddSingleton<IQuickActionPlatform, QuickActionPlatform>();
        services.AddSingleton<IHomeWidget, HomeWidget>();
        services.AddSingleton<IWebDataCleaner, WebDataCleaner>();
        services.AddSingleton<INetworkStatus, NetworkStatus>();
        // Kassa's offline queue and last loaded data (Core's OrderQueue), in the app's own data folder.
        services.AddSingleton<IOfflineOrderStore>(_ => new FileOfflineOrderStore(Path.Join(FileSystem.AppDataDirectory, "offline")));
        services.AddSingleton<AppNavigator>();
        services.AddSingleton<IAppNavigator>(sp => sp.GetRequiredService<AppNavigator>());
        services.AddSingleton<WebSession>();

        // Pages.
        services.AddTransient<PosPage>();
        services.AddTransient<ScreensaverPage>();
        services.AddTransient<AdminTopUpPage>();
        services.AddTransient<ProfilePage>();
        services.AddTransient<MorePage>();
        services.AddTransient<SettingsPage>();
        services.AddTransient<NotificationsPage>();
        services.AddTransient<OrdersPage>();
        services.AddTransient<TopUpsPage>();
        services.AddTransient<SaldoTransferPage>();
        services.AddTransient<ProductWishesPage>();
        services.AddTransient<SaldoListPage>();
        services.AddTransient<LeaderboardPage>();
        services.AddTransient<StatsPage>();
        services.AddTransient<AchievementsPage>();
        services.AddTransient<AchievementDetailPage>();
        services.AddTransient<UserProfilePage>();
        services.AddTransient<AboutPage>();
        services.AddTransient<DiscoverPage>();
        services.AddTransient<EventsPage>();
        services.AddTransient<EventDetailPage>();
        services.AddTransient<EventEditPage>();
        services.AddTransient<QuoteEditPage>();
        services.AddTransient<QuotesPage>();
        services.AddTransient<QuoteDetailPage>();
        services.AddTransient<EventPollDetailPage>();
        services.AddTransient<ChooserPage>();
        // Transient: AppNavigator creates one per AppShell (one per sign-in) and releases it on sign-out, so
        // no SPA state of a previous user survives.
        services.AddTransient<WebPage>();
        services.AddTransient<WelcomePage>();
        services.AddTransient<LoginPage>();
        services.AddTransient<AppShell>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }

    /// <summary>
    /// Release builds get the production URL from the csproj. Debug builds talk to a local
    /// `npm run start:mobile` dev server, which proxies /api to the API (Android emulators reach the
    /// host machine on 10.0.2.2). The API defaults to the SPA's origin.
    /// </summary>
    private static AppEndpoints CreateEndpoints()
    {
        var metadata = typeof(MauiProgram).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToList();
        var api = metadata.FirstOrDefault(m => m.Key == "SssklApiUrl")?.Value;
        var web = metadata.FirstOrDefault(m => m.Key == "SssklWebUrl")?.Value;
        // Debug-only defaults for the local dev server: 10.0.2.2 is the Android emulator's alias for the host
        // machine, and it serves plain HTTP. Release builds always set SssklWebUrl (https).
        var host = OperatingSystem.IsAndroid() ? "10.0.2.2" : "localhost"; // NOSONAR
        var webUrl = new Uri(web ?? $"http://{host}:4300"); // NOSONAR
        return new AppEndpoints(api is null ? webUrl : new Uri(api), webUrl);
    }
}
