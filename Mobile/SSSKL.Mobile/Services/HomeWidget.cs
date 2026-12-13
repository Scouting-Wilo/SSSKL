using SSSKL.Mobile.Core.Widgets;

namespace SSSKL.Mobile.Services;

/// <summary>
/// Core's <see cref="IHomeWidget"/>. Android: the App Widget (Platforms/Android/SaldoWidgetProvider), which reads the
/// snapshot from its own SharedPreferences file. iOS has no widget yet: a WidgetKit extension has to be built with
/// Xcode and needs an App Group to share the snapshot (docs/mobile-release.md), so nothing is stored there.
/// Platform failures are rethrown as <see cref="InvalidOperationException"/>, as the port asks.
/// </summary>
public sealed class HomeWidget : IHomeWidget
{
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
#else
        _ = entries;
#endif
    }
}
