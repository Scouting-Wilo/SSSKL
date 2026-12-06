using Foundation;
using SSSKL.Mobile.Services;
using UIKit;
using UserNotifications;

namespace SSSKL.Mobile;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        // Before launching finishes, so a tap on a push that starts the app reaches the delegate.
        UNUserNotificationCenter.Current.Delegate = new PushPlatform.NotificationDelegate();
        return base.FinishedLaunching(application, launchOptions);
    }

    // Objective-C calls these on the delegate instance, so they can't be static.
#pragma warning disable CA1822
    [Export("application:didRegisterForRemoteNotificationsWithDeviceToken:")]
    public void RegisteredForRemoteNotifications(UIApplication application, NSData deviceToken) =>
        PushPlatform.OnRegistered(deviceToken);

    [Export("application:didFailToRegisterForRemoteNotificationsWithError:")]
    public void FailedToRegisterForRemoteNotifications(UIApplication application, NSError error) =>
        PushPlatform.OnRegistrationFailed(error);
#pragma warning restore CA1822
}
