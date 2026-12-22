namespace SSSKL.Mobile.Core.Navigation;

/// <summary>An entry of the app icon's quick actions (long-press): a native page of the app.</summary>
/// <param name="Id">Stable id (Android keeps pinned shortcuts by it).</param>
/// <param name="Icon">The image's file name, e.g. <c>ti_wallet.png</c> (MAUI turns the SVG into it).</param>
/// <param name="Path">The SPA route it opens; always one of <see cref="NativeRoutes"/>.</param>
public sealed record QuickAction(string Id, string Title, string Icon, string Path);

/// <summary>The app icon's quick actions (Android shortcuts, iOS home screen quick actions).</summary>
public interface IQuickActionPlatform
{
    /// <summary>Replaces the quick actions; an empty list removes them (signed out). Never throws.</summary>
    Task SetAsync(IReadOnlyList<QuickAction> actions);
}

/// <summary>
/// Pages the app is asked to open by a quick action on its icon or a tap on its home-screen widget. Like
/// <see cref="AppLinks"/>, the request waits until the tabs show (start-up or sign-in); when the app turns out to be
/// signed out it is dropped (<see cref="Discard"/>), so the app just opens.
/// </summary>
public sealed class LaunchActions
{
    /// <summary>
    /// The app's own URL scheme (iOS Info.plist <c>CFBundleURLTypes</c>): the iOS home-screen widget opens
    /// <c>nl.scoutingwilo.ssskl://open?path=&lt;route&gt;</c> (SSSKL.Mobile.Widget's <c>WidgetLinks</c>).
    /// </summary>
    public const string UrlScheme = "nl.scoutingwilo.ssskl";

    private readonly Lock _lock = new();
    private string? _pending;

    /// <summary>
    /// The route of an <see cref="UrlScheme"/> URL: its <c>path</c> query value; an empty string when it has none
    /// (just open the app); null for other URLs. The route still goes through <see cref="Offer"/>.
    /// </summary>
    public static string? PathFromUrl(Uri? url)
    {
        if (url is null || !url.IsAbsoluteUri
            || !string.Equals(url.Scheme, UrlScheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(url.Host, "open", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        foreach (var part in url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            if (separator > 0 && part[..separator] == "path")
            {
                return Uri.UnescapeDataString(part[(separator + 1)..].Replace('+', ' '));
            }
        }
        return "";
    }

    /// <summary>
    /// Keeps the page until the app can open it; a newer one replaces it. Only native pages are accepted: the request
    /// can come from another app (MainActivity is exported), so it never reaches the WebView.
    /// </summary>
    /// <returns>Whether the path is one the app opens.</returns>
    public bool Offer(string? path)
    {
        if (NativeRoutes.Resolve(path) is null)
        {
            return false;
        }
        lock (_lock)
        {
            _pending = path!.Trim();
        }
        return true;
    }

    /// <summary>The page waiting to be opened, once; null when there is none.</summary>
    public string? TakePending()
    {
        lock (_lock)
        {
            var path = _pending;
            _pending = null;
            return path;
        }
    }

    /// <summary>Signed out: forget the request instead of opening it after the next sign-in.</summary>
    public void Discard() => TakePending();
}
