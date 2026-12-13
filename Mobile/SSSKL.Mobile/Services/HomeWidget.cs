using SSSKL.Mobile.Core.Widgets;

namespace SSSKL.Mobile.Services;

/// <summary>
/// Core's <see cref="IHomeWidget"/>. Android: the App Widget (Platforms/Android/SaldoWidgetProvider), which reads the
/// snapshot from its own SharedPreferences file. iOS has no widget yet: a WidgetKit extension has to be built with
/// Xcode and needs an App Group to share the snapshot (docs/mobile-release.md), so nothing is stored there.
/// </summary>
public sealed class HomeWidget : IHomeWidget
{
    public void Save(HomeWidgetSnapshot snapshot)
    {
#if ANDROID
        SaldoWidgetProvider.Store(snapshot.ToEntries());
#endif
    }

    public void Clear()
    {
#if ANDROID
        SaldoWidgetProvider.Store(null);
#endif
    }
}
