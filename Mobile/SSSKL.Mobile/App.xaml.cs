using System.Globalization;
using SSSKL.Mobile.Core.Auth;
using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Core.Popups;
using SSSKL.Mobile.Core.Security;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Presentation.Services;
using SSSKL.Mobile.Services;

namespace SSSKL.Mobile;

public partial class App : Application
{
    private readonly AppNavigator _navigator;
    private readonly AuthSession _session;
    private readonly AchievementPopupCoordinator _achievements;
    private readonly NotificationInbox _notifications;
    private readonly OrderQueue _orderQueue;
    private readonly FestivePreference _festive;
    private readonly AppLock _appLock;

    public App(AppNavigator navigator, AuthSession session, AchievementPopupCoordinator achievements, NotificationInbox notifications, ThemePreference theme,
        OrderQueue orderQueue, FestivePreference festive, AppLock appLock)
    {
        // Dutch UI: prices as "€ 1,50" in bindings with StringFormat.
        var dutch = CultureInfo.GetCultureInfo("nl-NL");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = dutch;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = dutch;

        InitializeComponent();
        // The colour mode picked in the settings, before the first page is created.
        UserAppTheme = ThemeApplier.ToAppTheme(theme.Mode);
        _navigator = navigator;
        _session = session;
        _achievements = achievements;
        _notifications = notifications;
        _orderQueue = orderQueue;
        _festive = festive;
        _appLock = appLock;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // The splash screen's colour (the logo's background), until the first real page is set.
        var window = new Window(new ContentPage { BackgroundColor = (Color)Resources["Brand"] }) { Title = "SSSKL" };
        window.Created += async (_, _) =>
        {
            // The Christmas look: the admins' setting, signed in or not (the welcome page snows too).
            _ = _festive.RefreshAsync();
            await _navigator.StartAsync(window);
        };
        // The app lock counts its 5 minutes from here.
        window.Stopped += (_, _) => _appLock.Backgrounded();
        window.Resumed += async (_, _) =>
        {
            _ = _festive.RefreshAsync();
            if (await _session.IsSignedInAsync())
            {
                if (_appLock.Resumed())
                {
                    await _navigator.ShowAppLockAsync();
                }
                // Notifications may have arrived (as push messages) while the app was in the background.
                // Kassa's queued orders go as soon as the app is back (also when the connection returned meanwhile).
                await Task.WhenAll(_achievements.CheckOnResumeAsync(), _notifications.RefreshAsync(), _orderQueue.SendPendingAsync());
            }
        };
        return window;
    }
}
