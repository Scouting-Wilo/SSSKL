using System.Reflection;
using SSSKL.Mobile.Core.Services;

namespace SSSKL.Mobile.Services;

/// <summary>
/// MAUI's <see cref="Map"/> (the phone's maps app) and whether pages can show a map: always on iOS (MapKit), on
/// Android only in builds with a Google Maps SDK key (-p:SssklGoogleMapsAndroidKey, see the csproj).
/// </summary>
public sealed class MapsApp : IMapsApp
{
    public bool CanShowMap { get; } = OperatingSystem.IsIOS() || HasAndroidKey();

    public async Task<bool> OpenAsync(MapPlace place, bool directions)
    {
        try
        {
            return await MainThread.InvokeOnMainThreadAsync(() => Map.Default.TryOpenAsync(
                place.Latitude,
                place.Longitude,
                new MapLaunchOptions
                {
                    Name = place.Name ?? string.Empty,
                    NavigationMode = directions ? NavigationMode.Default : NavigationMode.None
                }));
        }
        catch (FeatureNotSupportedException)
        {
            // No maps app for this request (e.g. directions without Google Maps): the caller opens the browser.
            return false;
        }
    }

    private static bool HasAndroidKey() =>
        typeof(MapsApp).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Any(m => m.Key == "SssklGoogleMaps" && m.Value == "true");
}
