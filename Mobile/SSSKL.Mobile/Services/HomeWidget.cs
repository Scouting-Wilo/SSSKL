using SSSKL.Mobile.Core.Widgets;
#if IOS
using System.Runtime.InteropServices;
using Foundation;
using ObjCRuntime;
#endif

namespace SSSKL.Mobile.Services;

/// <summary>
/// Core's <see cref="IHomeWidget"/>. Android: the App Widget (Platforms/Android/SaldoWidgetProvider), which reads the
/// snapshot from its own SharedPreferences file. iOS: the WidgetKit extension (Mobile/SSSKL.Mobile.Widget), which
/// reads it from the App Group's <c>UserDefaults</c>; after writing, the app asks WidgetKit to reload it through the
/// widget's framework (<c>SSSKLWidgetReloader</c>; WidgetKit's <c>WidgetCenter</c> is Swift-only).
/// Platform failures are rethrown as <see cref="InvalidOperationException"/>, as the port asks.
/// </summary>
public sealed class HomeWidget : IHomeWidget
{
    /// <summary>The App Group of the app and the widget (both entitlements files; SSSKL.Mobile.Widget's <c>sssklAppGroup</c>).</summary>
    public const string AppGroup = "group.nl.scoutingwilo.ssskl";

    public void Save(HomeWidgetSnapshot snapshot) => Store(snapshot.ToEntries());

    public void Clear() => Store(null);

    private static void Store(IReadOnlyDictionary<string, string>? entries)
    {
#if ANDROID
        try
        {
            SaldoWidgetProvider.Store(entries);
        }
        catch (Java.Lang.Exception ex)
        {
            throw new InvalidOperationException("The home-screen widget could not be updated.", ex);
        }
#elif IOS
        try
        {
            StoreInAppGroup(entries);
        }
        catch (ObjCException ex)
        {
            throw new InvalidOperationException("The home-screen widget could not be updated.", ex);
        }
#else
        _ = entries;
#endif
    }

#if IOS
    /// <summary>Every key the snapshot can have: removed first, so an event that's gone doesn't linger.</summary>
    private static readonly string[] Keys =
    [
        HomeWidgetSnapshot.SaldoKey, HomeWidgetSnapshot.UpdatedKey, HomeWidgetSnapshot.EventIdKey,
        HomeWidgetSnapshot.EventTitleKey, HomeWidgetSnapshot.EventStartKey, HomeWidgetSnapshot.EventEndKey
    ];

    private static void StoreInAppGroup(IReadOnlyDictionary<string, string>? entries)
    {
        // Without the App Group entitlement this is a suite private to the app: the widget then just shows
        // "Log in in de app".
        using var defaults = new NSUserDefaults(AppGroup, NSUserDefaultsType.SuiteName);
        foreach (var key in Keys)
        {
            defaults.RemoveObject(key);
        }
        foreach (var (key, value) in entries ?? new Dictionary<string, string>())
        {
            defaults.SetString(value, key);
        }
        ReloadWidgets();
    }

    /// <summary>Sends <c>+[SSSKLWidgetReloader reloadAll]</c> (SSSKLWidgetCore.framework, embedded by the build).</summary>
    private static void ReloadWidgets()
    {
        var reloader = Class.GetHandle("SSSKLWidgetReloader");
        if (reloader == IntPtr.Zero)
        {
            throw new InvalidOperationException("SSSKLWidgetCore.framework is missing from the app bundle.");
        }
        SendVoid(reloader, Selector.GetHandle("reloadAll"));
    }

    [DllImport(Constants.ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern void SendVoid(IntPtr receiver, IntPtr selector);
#endif
}
