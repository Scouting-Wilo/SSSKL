using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Navigation;
#if ANDROID
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
#elif IOS
using Foundation;
using UIKit;
#endif

namespace SSSKL.Mobile.Services;

/// <summary>
/// Core's <see cref="IQuickActionPlatform"/>: the app icon's long-press menu. Android: dynamic shortcuts (Android 7.1+,
/// ShortcutManager); iOS: home screen quick actions (UIApplication.ShortcutItems). Each opens its page through
/// <see cref="LaunchActionReceiver"/>. Icons are the app's Tabler images (MauiImage turns ti_*.svg into drawables and
/// bundle images of the same name). Singleton.
/// </summary>
public sealed class QuickActionPlatform(ILogger<QuickActionPlatform> logger) : IQuickActionPlatform
{
    public Task SetAsync(IReadOnlyList<QuickAction> actions) => MainThread.InvokeOnMainThreadAsync(() =>
    {
        try
        {
            Set(actions);
        }
        catch (Exception ex) when (PlatformFailures.IsPlatformFailure(ex))
        {
            // A launcher that refuses shortcuts (rate limits, an odd Android build) must not break sign-in or sign-out.
            logger.LogWarning(ex, "Setting the quick actions failed");
        }
    });

#if ANDROID
    private static void Set(IReadOnlyList<QuickAction> actions)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(25))
        {
            return;
        }
        var context = Android.App.Application.Context;
        if (context.GetSystemService(Context.ShortcutService) is not ShortcutManager manager)
        {
            return;
        }
        if (actions.Count == 0)
        {
            manager.RemoveAllDynamicShortcuts();
            return;
        }
        var shortcuts = new List<ShortcutInfo>();
        foreach (var action in actions)
        {
            var builder = new ShortcutInfo.Builder(context, action.Id);
            builder.SetShortLabel(action.Title);
            builder.SetLongLabel(action.Title);
            builder.SetIntent(LaunchActionReceiver.OpenIntent(context, action.Path));
            var icon = context.Resources?.GetIdentifier(Path.GetFileNameWithoutExtension(action.Icon), "drawable", context.PackageName) ?? 0;
            if (icon != 0)
            {
                builder.SetIcon(Icon.CreateWithResource(context, icon));
            }
            shortcuts.Add(builder.Build());
        }
        manager.SetDynamicShortcuts(shortcuts);
    }
#elif IOS
    private static void Set(IReadOnlyList<QuickAction> actions) =>
        UIApplication.SharedApplication.ShortcutItems = actions
            .Select(action => new UIApplicationShortcutItem(
                LaunchActionReceiver.ShortcutType,
                action.Title,
                null,
                UIApplicationShortcutIcon.FromTemplateImageName(Path.GetFileNameWithoutExtension(action.Icon)),
                new NSDictionary<NSString, NSObject>(
                    [new NSString(LaunchActionReceiver.PathKey)],
                    [new NSString(action.Path)])))
            .ToArray();
#else
    private static void Set(IReadOnlyList<QuickAction> actions)
    {
        // No quick actions on other platforms (the net11.0 compile check).
    }
#endif
}
