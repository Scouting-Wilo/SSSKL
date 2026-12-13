using SSSKL.Mobile.Core.Configuration;

namespace SSSKL.Mobile.Core.Navigation;

/// <summary>
/// Universal links (iOS) and Android App Links: a link to the site that the system opens in the app. The
/// site lists the paths it hands over (Frontend/public/.well-known/apple-app-site-association, the Android
/// intent filter in AndroidManifest.xml); keep those in step with <see cref="HandledPrefixes"/>.
/// </summary>
public sealed class AppLinks(AppEndpoints endpoints)
{
    /// <summary>The SPA routes that open in the app (the native pages of <see cref="NativeRoutes"/>).</summary>
    public static readonly IReadOnlyList<string> HandledPrefixes =
        ["/events", "/quotes", "/achievements", "/leaderboard", "/stats", "/notifications", "/pos", "/orders/personal"];

    /// <summary>
    /// An event's share link (the API's page with the link preview for WhatsApp and the like); the app opens the
    /// event itself. Also listed in the site's apple-app-site-association and the Android intent filter.
    /// </summary>
    public const string SharedEventPrefix = "/share/events/";

    /// <summary>The first share links (v3.19.1), under /api; still served and still opened in the app.</summary>
    public const string LegacySharedEventPrefix = "/api/share/events/";

    /// <summary>Both share link prefixes.</summary>
    public static readonly IReadOnlyList<string> SharedEventPrefixes = [SharedEventPrefix, LegacySharedEventPrefix];

    private readonly Lock _lock = new();
    private string? _pending;

    /// <summary>
    /// The SPA path (with its query) of a link to the site, or null for links the app doesn't open: other
    /// hosts, and API, hub or well-known URLs (a calendar download must reach the browser). An event's share link
    /// gives the event's path.
    /// </summary>
    public string? PathFor(Uri? link)
    {
        if (link is null || !link.IsAbsoluteUri
            || link.Scheme is not ("https" or "http")
            || !string.Equals(link.Host, endpoints.WebBaseUrl.Host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var path = link.AbsolutePath;
        foreach (var prefix in SharedEventPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var id = path[prefix.Length..].TrimEnd('/');
                return id.Length > 0 && !id.Contains('/') ? "/events/" + id : null;
            }
        }
        if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/hubs/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/.well-known/", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        return link.PathAndQuery;
    }

    /// <summary>Keeps a link until the app can open it (after start-up or sign-in). A newer link replaces it.</summary>
    /// <returns>Whether the link is one the app opens.</returns>
    public bool Offer(Uri? link)
    {
        var path = PathFor(link);
        if (path is null)
        {
            return false;
        }
        lock (_lock)
        {
            _pending = path;
        }
        return true;
    }

    /// <summary>The link waiting to be opened, once; null when there is none.</summary>
    public string? TakePending()
    {
        lock (_lock)
        {
            var path = _pending;
            _pending = null;
            return path;
        }
    }
}
