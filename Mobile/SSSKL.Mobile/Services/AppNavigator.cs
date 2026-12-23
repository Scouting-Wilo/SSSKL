using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Auth;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Core.Popups;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Core.Security;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Domain.Auth;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Navigation;
using SSSKL.Mobile.Presentation.Services;
using SSSKL.Mobile.Views;

namespace SSSKL.Mobile.Services;

/// <summary>
/// Switches the window between the login WebView and the tab shell, and carries out navigation that
/// view models and the embedded SPA (ssskl-app:// actions) ask for.
/// </summary>
public sealed class AppNavigator(
    IServiceProvider services,
    AuthSession session,
    CurrentUserService currentUser,
    IWebDataCleaner webDataCleaner,
    WebSession webSession,
    AchievementPopupCoordinator achievements,
    WhatsNewCoordinator whatsNew,
    NotificationInbox notifications,
    PushRegistration push,
    PushEvents pushEvents,
    AppLinks appLinks,
    OrderQueue orderQueue,
    IOfflineOrderStore offlineStore,
    LaunchActions launchActions,
    IQuickActionPlatform quickActions,
    HomeWidgetUpdater homeWidget,
    AppLock appLock,
    IUserDialogs dialogs,
    ILogger<AppNavigator> logger) : IAppNavigator
{
    /// <summary>The "Meer" tab's route (AppShell.xaml); web pages are pushed on its stack.</summary>
    private const string MoreRoute = "more";

    private const string ProfileRoute = "profile";

    private Window? _window;
    /// <summary>The WebView page of the current shell, created on first use and reused (see <see cref="WebPage"/>).</summary>
    private WebPage? _webPage;
    /// <summary>The current tab shell; released when it is replaced (sign-out, new sign-in).</summary>
    private AppShell? _shell;
    private bool _started;
    /// <summary>The welcome page (signed out) is the root: quick actions and widget taps just open the app.</summary>
    private volatile bool _showingLogin;
    private bool _signingIn;
    /// <summary>"Ontdek SSSKL" opened by itself already (once per app run; the API keeps it seen after that).</summary>
    private bool _featureTourOpened;
    /// <summary>Drops taps that arrive while a page is being pushed (a double tap would push it twice).</summary>
    private bool _navigating;

    public async Task StartAsync(Window window)
    {
        _window = window;
        if (!_started)
        {
            _started = true;
            session.SessionExpired += (_, _) => MainThread.BeginInvokeOnMainThread(async () =>
            {
                await ResetAsync();
                await dialogs.AlertAsync(Texts.AppName, Texts.SessionExpired);
            });
            // A tapped push opens its page once the tabs are up; signed out, it waits for the next sign-in.
            pushEvents.Opened += (_, _) => MainThread.BeginInvokeOnMainThread(async () => await OpenPendingPushAsync());
            pushEvents.Received += async (_, _) => await notifications.RefreshAsync();
        }

        var tokens = await session.GetTokensAsync();
        webSession.Update(tokens);
        if (tokens is null)
        {
            ShowLogin();
        }
        else
        {
            // The app lock (when it is on) shows over the tabs before anything else.
            appLock.LockOnStart();
            ShowMain();
        }
    }

    /// <summary>Called by the login sheet (after dismissing itself) with the tokens the SPA obtained.</summary>
    public async Task CompleteSignInAsync(TokenSet tokens)
    {
        if (_signingIn)
        {
            return;
        }
        _signingIn = true;
        try
        {
            await session.SignInAsync(tokens);
            ShowMain();
        }
        finally
        {
            _signingIn = false;
        }
    }

    public async Task SignOutAsync()
    {
        await ResetAsync();
    }

    /// <summary>The app lock's screen while it shows; completes when it is gone.</summary>
    private AppLockPage? _lockPage;
    /// <summary>Set while the app is locked: the start-up popups and the push permission wait for it.</summary>
    private TaskCompletionSource? _unlockGate;

    /// <summary>
    /// Shows the app lock's screen over everything (also over popups and sheets) while <see cref="AppLock.IsLocked"/>;
    /// signed out there is nothing to lock.
    /// </summary>
    public Task ShowAppLockAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (_lockPage is not null)
        {
            return;
        }
        if (!appLock.IsLocked || _showingLogin || _window?.Page is not { } root)
        {
            OpenUnlockGate();
            return;
        }
        _unlockGate ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var page = _lockPage = new AppLockPage(appLock, SignOutAsync);
        _ = page.Closed.ContinueWith(_ =>
        {
            _lockPage = null;
            OpenUnlockGate();
        }, TaskScheduler.Default);
        await root.Navigation.PushModalAsync(page, animated: false);
    });

    private void OpenUnlockGate()
    {
        var gate = _unlockGate;
        _unlockGate = null;
        gate?.TrySetResult();
    }

    /// <summary>The kiosk screensaver while it shows (one at a time).</summary>
    private ScreensaverPage? _screensaver;

    public async Task ShowScreensaverAsync()
    {
        if (_screensaver is not null)
        {
            return;
        }
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (_screensaver is not null || _window?.Page is not { } root || root.Navigation.ModalStack.Count > 0)
            {
                // Something modal is open (a popup, the login sheet): leave it alone.
                return;
            }
            var page = _screensaver = services.GetRequiredService<ScreensaverPage>();
            try
            {
                await root.Navigation.PushModalAsync(page, animated: true);
                await page.Closed;
            }
            finally
            {
                _screensaver = null;
            }
        });
    }

    public async Task<bool> ShowTopUpAsync(TopUpTarget target)
    {
        var page = await MainThread.InvokeOnMainThreadAsync<AdminTopUpPage?>(async () =>
        {
            if (_window?.Page is not { } root)
            {
                return null;
            }
            var sheet = services.GetRequiredService<AdminTopUpPage>();
            sheet.Prepare(target);
            // On top of whatever is modal already (none usually); pushes from the top page so it shows over it.
            var modals = root.Navigation.ModalStack;
            var host = modals.Count > 0 ? modals[^1] : root;
            await host.Navigation.PushModalAsync(sheet, animated: true);
            return sheet;
        });
        return page is not null && await page.Result;
    }

    /// <summary>
    /// A universal link / App Link the system handed to the app (MauiProgram's lifecycle events). Opens it
    /// now when signed in; otherwise it waits for the shell (start-up or sign-in, see <see cref="ShowMain"/>).
    /// </summary>
    public void OpenAppLink(Uri link)
    {
        if (appLinks.Offer(link))
        {
            MainThread.BeginInvokeOnMainThread(() => _ = OpenPendingLinkAsync());
        }
    }

    /// <summary>
    /// A quick action on the app icon or a tap on the home-screen widget (Services/LaunchActionReceiver): opens the
    /// page now when the tabs show, or once start-up finds the app signed in. Signed out, the app just opens.
    /// </summary>
    public void OpenLaunchAction(string path)
    {
        if (_showingLogin)
        {
            return;
        }
        if (launchActions.Offer(path))
        {
            MainThread.BeginInvokeOnMainThread(() => _ = OpenPendingLinkAsync());
        }
    }

    /// <summary>Opens a waiting quick action / widget tap, or else a waiting app link, once the tabs show.</summary>
    private async Task OpenPendingLinkAsync()
    {
        if (_shell is null || Shell.Current != _shell || (launchActions.TakePending() ?? appLinks.TakePending()) is not { } path)
        {
            return;
        }
        logger.LogInformation("Opening {Path} from a link, quick action or widget", path);
        await OpenAsync(path);
    }

    public Task OpenAsync(string path) => NativeRoutes.Resolve(path) switch
    {
        null => OpenWebAsync(path.TrimStart('/')),
        { Page: NativePage.Pos } => SwitchTabAsync("pos"),
        { Page: NativePage.Notifications } => OpenNotificationsAsync(),
        { Page: NativePage.Profile } => OpenProfileAsync(),
        { Page: NativePage.Settings } => OpenSettingsAsync(),
        // Your own profile is the Profiel tab.
        { Page: NativePage.UserProfile, Id: var id } when id == currentUser.User?.Id => OpenProfileAsync(),
        { Page: NativePage.Orders } route => PushAsync<OrdersPage>(route),
        { Page: NativePage.TopUps } when currentUser.ShowsSaldo => SwitchTabAsync("saldo"),
        // No Saldo tab while the account waits for approval: pushed, like before it was a tab.
        { Page: NativePage.TopUps } route => PushAsync<TopUpsPage>(route),
        { Page: NativePage.SaldoList } route => PushAsync<SaldoListPage>(route),
        { Page: NativePage.UserProfile } route => PushAsync<UserProfilePage>(route),
        { Page: NativePage.Leaderboard } route => PushAsync<LeaderboardPage>(route),
        { Page: NativePage.Stats } route => PushAsync<StatsPage>(route),
        { Page: NativePage.Achievements } route => PushAsync<AchievementsPage>(route),
        { Page: NativePage.AchievementDetail } route => PushAsync<AchievementDetailPage>(route),
        { Page: NativePage.About } route => PushAsync<AboutPage>(route),
        { Page: NativePage.Events } => SwitchTabAsync("events"),
        { Page: NativePage.EventDetail } route => PushAsync<EventDetailPage>(route),
        { Page: NativePage.EventEdit } route => PushAsync<EventEditPage>(route),
        { Page: NativePage.Quotes } route => PushAsync<QuotesPage>(route),
        { Page: NativePage.QuoteDetail } route => PushAsync<QuoteDetailPage>(route),
        { Page: NativePage.QuoteEdit } route => PushAsync<QuoteEditPage>(route),
        { Page: NativePage.Chooser } route => PushAsync<ChooserPage>(route),
        { Page: NativePage.EventPollDetail } route => PushAsync<EventPollDetailPage>(route),
        { Page: NativePage.Discover } route => PushAsync<DiscoverPage>(route),
        { Page: NativePage.SaldoTransfer } route => PushAsync<SaldoTransferPage>(route),
        { Page: NativePage.ProductWishes } route => PushAsync<ProductWishesPage>(route),
        _ => OpenWebAsync(path.TrimStart('/'))
    };

    /// <summary>Pushes a native page on the current tab (back returns to where you were).</summary>
    private Task PushAsync<TPage>(NativeRoute route) where TPage : Page => GuardedAsync(async shell =>
    {
        var page = services.GetRequiredService<TPage>();
        (page as INativePage)?.Prepare(route);
        await shell.Navigation.PushAsync(page);
    });

    /// <summary>
    /// Shows an SPA route on the "Meer" tab: on top of what that tab shows (so back returns there), or in
    /// place when the web page is already on top.
    /// </summary>
    public Task OpenWebAsync(string path) => GuardedAsync(async shell =>
    {
        var page = _webPage ??= services.GetRequiredService<WebPage>();
        if (shell.CurrentItem?.CurrentItem?.Route != MoreRoute)
        {
            await shell.GoToAsync("//" + MoreRoute);
        }

        var stack = shell.Navigation.NavigationStack;
        if (stack.Count > 0 && stack[^1] == page)
        {
            Forget(page.ShowAsync(path));
            return;
        }
        if (stack.Contains(page))
        {
            await shell.Navigation.PopToRootAsync(false);
        }
        // Start (and hide the old page) before the push animation; the page fades in once rendered. Not
        // awaited here: the guard must not block other taps while the SPA renders.
        Forget(page.ShowAsync(path));
        await shell.Navigation.PushAsync(page);
    });

    public Task OpenSettingsAsync() => GuardedAsync(async shell =>
    {
        if (TopPage(shell) is SettingsPage)
        {
            return;
        }
        await shell.Navigation.PushAsync(services.GetRequiredService<SettingsPage>());
    });

    /// <summary>Your profile: the Profiel tab.</summary>
    public Task OpenProfileAsync() => SwitchTabAsync(ProfileRoute);

    /// <summary>Notificaties: pushed on the Profiel tab, where its card is (back returns to your profile).</summary>
    private Task OpenNotificationsAsync() => GuardedAsync(async shell =>
    {
        if (shell.CurrentItem?.CurrentItem?.Route != ProfileRoute)
        {
            await shell.GoToAsync("//" + ProfileRoute);
        }
        if (TopPage(shell) is NotificationsPage)
        {
            return;
        }
        if (shell.Navigation.NavigationStack.Count > 1)
        {
            await shell.Navigation.PopToRootAsync(false);
        }
        await shell.Navigation.PushAsync(services.GetRequiredService<NotificationsPage>());
    });

    /// <summary>Switches to a tab (a route in AppShell.xaml).</summary>
    private Task SwitchTabAsync(string route) => GuardedAsync(shell => shell.GoToAsync("//" + route));

    public Task CloseAsync() => GuardedAsync(async shell =>
    {
        if (shell.Navigation.NavigationStack.Count > 1)
        {
            await shell.Navigation.PopAsync();
        }
    });

    /// <summary>Handles <c>ssskl-app://&lt;action&gt;</c> navigations from the embedded SPA.</summary>
    /// <param name="path">For <c>open</c>: the SPA route the app shows natively.</param>
    public Task HandleNativeActionAsync(string action, string? path = null) => action switch
    {
        "pos" => SwitchTabAsync("pos"),
        "profile" => OpenProfileAsync(),
        "settings" => OpenSettingsAsync(),
        "logout" => SignOutAsync(),
        "open" when path is not null => OpenFromWebAsync(path),
        _ => Task.CompletedTask
    };

    /// <summary>
    /// The SPA in the WebView went to a route the app has natively (e.g. the event it just saved): close the
    /// WebView page, and show the native page, unless the page under it already is that one (it reloads
    /// when it reappears).
    /// </summary>
    private async Task OpenFromWebAsync(string path)
    {
        var route = NativeRoutes.Resolve(path);
        if (route is null)
        {
            return;
        }
        var showing = false;
        await GuardedAsync(async shell =>
        {
            if (TopPage(shell) is WebPage)
            {
                await shell.Navigation.PopAsync();
            }
            showing = TopPage(shell) is INativePage page && page.Route == route;
        });
        if (!showing)
        {
            await OpenAsync(path);
        }
    }

    private void Forget(Task task) =>
        task.ContinueWith(t => logger.LogWarning(t.Exception, "Showing a web page failed"),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

    private async Task GuardedAsync(Func<Shell, Task> navigate)
    {
        if (_navigating || Shell.Current is not { } shell)
        {
            return;
        }
        _navigating = true;
        try
        {
            await navigate(shell);
        }
        catch (Exception ex)
        {
            // A navigation that fails (e.g. the shell was replaced meanwhile) must not crash the app.
            logger.LogWarning(ex, "Navigation failed");
        }
        finally
        {
            _navigating = false;
        }
    }

    private async Task ResetAsync()
    {
        appLock.Reset();
        OpenUnlockGate();
        // While the session's tokens still work: stop pushes for this user to this device.
        await push.UnregisterAsync();
        await session.SignOutAsync();
        currentUser.Clear();
        // The user's queued orders stay on the device for their next sign-in; Kassa's data (everyone's names) goes.
        orderQueue.Unload();
        try
        {
            await offlineStore.ClearSnapshotAsync();
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Removing the POS snapshot failed");
        }
        notifications.Clear();
        webSession.Update(null);
        await webDataCleaner.ClearAsync();
        DetachWebPage();
        ReleaseShell();
        ShowLogin();
    }

    /// <summary>
    /// Signed out: the welcome page, which opens the SPA login as a sheet. No quick actions, and the home-screen
    /// widget asks to sign in.
    /// </summary>
    private void ShowLogin()
    {
        _showingLogin = true;
        launchActions.Discard();
        homeWidget.Clear();
        SetQuickActions([]);
        SetRoot(services.GetRequiredService<WelcomePage>());
    }

    /// <summary>Sets the app icon's quick actions (main thread inside the platform code; never throws).</summary>
    private void SetQuickActions(IReadOnlyList<QuickAction> actions) =>
        quickActions.SetAsync(actions).ContinueWith(t => logger.LogWarning(t.Exception, "Setting the quick actions failed"),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

    /// <summary>Frees the web page of the previous shell, so no SPA state of a previous user survives.</summary>
    private void DetachWebPage()
    {
        var page = _webPage;
        _webPage = null;
        if (page is not null)
        {
            MainThread.BeginInvokeOnMainThread(page.Release);
        }
    }

    private void ShowMain()
    {
        // A new shell gets a new web page on first use.
        DetachWebPage();
        ReleaseShell();
        _showingLogin = false;
        _shell = services.GetRequiredService<AppShell>();
        SetRoot(_shell);
        if (appLock.IsLocked)
        {
            _unlockGate ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            // Queued after SetRoot, so it goes over the new shell.
            MainThread.BeginInvokeOnMainThread(() => _ = ShowAppLockAsync());
        }
        SetQuickActions(QuickActionMenu.For(currentUser.User));
        // After SetRoot (queued on the main thread), so the link (or quick action) is pushed on the new shell.
        MainThread.BeginInvokeOnMainThread(() => _ = OpenPendingLinkAsync());
        _ = RunStartupChecksAsync();
    }

    /// <summary>Stops the previous shell listening to the singletons, so it can be collected.</summary>
    private void ReleaseShell()
    {
        var shell = _shell;
        _shell = null;
        if (shell is not null)
        {
            MainThread.BeginInvokeOnMainThread(shell.Release);
        }
    }

    private void SetRoot(Page page)
    {
        if (_window is not null)
        {
            MainThread.BeginInvokeOnMainThread(() => _window.Page = page);
        }
    }

    /// <summary>"What's new" first, then new achievements; popups are shown one after another.</summary>
    private async Task RunStartupChecksAsync()
    {
        try
        {
            await currentUser.RefreshAsync();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Loading the current user failed");
        }
        if (currentUser.User is { } user)
        {
            // Now that the switched-off features are known.
            SetQuickActions(QuickActionMenu.For(user));
            // Sends the orders that waited (e.g. from before the app was closed). Logs its own failures.
            _ = orderQueue.UseUserAsync(user.Id);
        }
        // Logs its own failures.
        await notifications.RefreshAsync();
        // The app was opened by tapping a push.
        await MainThread.InvokeOnMainThreadAsync(OpenPendingPushAsync);
        // Nothing asks or pops up over the app lock: wait until it is unlocked.
        if (_unlockGate is { } gate)
        {
            await gate.Task;
        }
        // Asks for notification permission as soon as the tabs show (the system asks only once) and registers on
        // every start: tokens rotate. Runs next to the popups, so neither waits for the other. Logs its own failures.
        var pushRegistration = push.RegisterAsync();
        // The coordinators log expected failures themselves; anything else must not skip the achievement
        // check (unseen achievements are only shown from here and on resume).
        try
        {
            await whatsNew.CheckAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Checking what's new failed");
        }
        try
        {
            await achievements.CheckAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Checking unseen achievements failed");
        }
        await MainThread.InvokeOnMainThreadAsync(OpenFeatureTourAsync);
        await pushRegistration;
    }

    /// <summary>
    /// Opens "Ontdek SSSKL" once for a member who hasn't seen it (<see cref="FeatureTour"/>), unless a tapped push
    /// or a link already opened a page. Main thread.
    /// </summary>
    private async Task OpenFeatureTourAsync()
    {
        if (_featureTourOpened || _shell is null || Shell.Current != _shell || !FeatureTour.ShouldOpen(currentUser.User))
        {
            return;
        }
        if (_shell.Navigation.NavigationStack.Count > 1)
        {
            return;
        }
        _featureTourOpened = true;
        await OpenAsync(NativeRoutes.DiscoverPath);
    }

    /// <summary>Opens the page of a tapped push, when signed in with the tabs showing. Main thread.</summary>
    private async Task OpenPendingPushAsync()
    {
        if (_shell is null || !await session.IsSignedInAsync())
        {
            return;
        }
        if (pushEvents.TakePendingOpen() is { } url)
        {
            await OpenAsync(url);
        }
    }

    /// <summary>The page on top of the shell's navigation stack, or null when it is empty.</summary>
    private static Page? TopPage(Shell shell)
    {
        var stack = shell.Navigation.NavigationStack;
        return stack.Count > 0 ? stack[^1] : null;
    }
}
