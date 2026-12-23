using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Core.Navigation;

/// <summary>The app's native screens that an SPA route can lead to.</summary>
public enum NativePage
{
    // Tabs
    Pos,
    Notifications,
    Profile,
    // Pushed on the current tab
    Settings,
    Orders,
    TopUps,
    SaldoList,
    UserProfile,
    Leaderboard,
    Stats,
    Achievements,
    AchievementDetail,
    About,
    Events,
    EventDetail,
    /// <summary>The event form: a new event (no id) or an existing one.</summary>
    EventEdit,
    Quotes,
    QuoteDetail,
    /// <summary>The quote form: a new quote (quotes?new, no id) or an existing one (quotes?edit=&lt;id&gt;).</summary>
    QuoteEdit,
    Chooser,
    /// <summary>A date poll: answer it, and (creator, admin) close it and plan the event. Its form stays in the SPA.</summary>
    EventPollDetail,
    /// <summary>"Ontdek SSSKL": what the app can do, with the onboarding checklist.</summary>
    Discover,
    /// <summary>"Saldo overmaken": send saldo to another member (<c>?to=</c> picks them), and what you sent and received.</summary>
    SaldoTransfer,
    /// <summary>"Productwensen": suggest products and upvote them; admins handle them.</summary>
    ProductWishes
}

/// <summary>An SPA route the app shows as a native page.</summary>
/// <param name="Id">The route's id segment (a user or achievement id), for pages that show one item.</param>
/// <param name="UserId">The <c>?userId=</c> of stats and achievements: another user's (null: your own); for
/// <see cref="NativePage.SaldoTransfer"/> the <c>?to=</c> recipient.</param>
/// <param name="PollId">The <c>?pollId=</c> of a new event: the closed date poll it is planned from.</param>
public sealed record NativeRoute(NativePage Page, string? Id = null, string? UserId = null, string? PollId = null);

/// <summary>
/// Which SPA routes the app shows natively. Menu entries, notification links (<c>LinkUri</c>, e.g.
/// <c>/achievements</c>) and SPA hand-overs all go through here; everything else opens in the WebView.
/// </summary>
public static class NativeRoutes
{
    /// <summary>Returns null for routes that only exist in the SPA.</summary>
    public static NativeRoute? Resolve(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var (segments, query) = Split(path);
        var userId = QueryValue(query, "userId");
        return segments switch
        {
            ["pos"] => new NativeRoute(NativePage.Pos),
            ["notifications"] => new NativeRoute(NativePage.Notifications),
            ["profile"] => new NativeRoute(NativePage.Profile),
            // Single tabs (?tab=security, ...) are only in the SPA's settings page.
            ["settings"] when QueryValue(query, "tab") is null => new NativeRoute(NativePage.Settings),
            ["orders", "personal"] or ["personal"] => new NativeRoute(NativePage.Orders),
            ["orders", "saldo"] => new NativeRoute(NativePage.TopUps),
            ["orders", "transfer"] => new NativeRoute(NativePage.SaldoTransfer, UserId: QueryValue(query, "to")),
            ["product-wishes"] => new NativeRoute(NativePage.ProductWishes),
            ["users"] => new NativeRoute(NativePage.SaldoList),
            // Not an SPA route (the SPA shows profiles in a drawer); the app's own link to a member's profile.
            ["users", var id] => new NativeRoute(NativePage.UserProfile, id),
            ["leaderboard"] => new NativeRoute(NativePage.Leaderboard),
            ["stats"] => new NativeRoute(NativePage.Stats, UserId: userId),
            ["achievements"] => new NativeRoute(NativePage.Achievements, UserId: userId),
            ["achievements", var id] when Guid.TryParse(id, out _) => new NativeRoute(NativePage.AchievementDetail, id),
            ["about"] => new NativeRoute(NativePage.About),
            ["discover"] => new NativeRoute(NativePage.Discover),
            ["events"] => new NativeRoute(NativePage.Events),
            ["events", "new"] => new NativeRoute(NativePage.EventEdit, PollId: GuidOrNull(QueryValue(query, "pollId"))),
            // The poll form (events/polls/new, events/polls/{id}/edit) stays in the SPA.
            ["events", "polls", var id] when Guid.TryParse(id, out _) => new NativeRoute(NativePage.EventPollDetail, id),
            ["events", var id] when Guid.TryParse(id, out _) => new NativeRoute(NativePage.EventDetail, id),
            ["events", var id, "edit"] when Guid.TryParse(id, out _) => new NativeRoute(NativePage.EventEdit, id),
            ["quotes"] when QueryValue(query, "edit") is { } editId => Guid.TryParse(editId, out _) ? new NativeRoute(NativePage.QuoteEdit, editId) : null,
            ["quotes"] when QueryValue(query, "new") is not null => new NativeRoute(NativePage.QuoteEdit),
            ["quotes"] => new NativeRoute(NativePage.Quotes),
            ["quotes", var id] when Guid.TryParse(id, out _) => new NativeRoute(NativePage.QuoteDetail, id),
            // Not an SPA route: the app's own finger chooser ("Vingeren").
            [ChooserPath] => new NativeRoute(NativePage.Chooser),
            _ => null
        };
    }

    /// <summary>The SPA route of "Saldo overmaken" (see <see cref="NativePage.SaldoTransfer"/>).</summary>
    public const string SaldoTransferPath = "orders/transfer";

    /// <summary>The SPA route of "Productwensen" (see <see cref="NativePage.ProductWishes"/>).</summary>
    public const string ProductWishesPath = "product-wishes";

    /// <summary>The SPA route of "Ontdek SSSKL" (see <see cref="NativePage.Discover"/>).</summary>
    public const string DiscoverPath = "discover";

    /// <summary>The app's path for "Vingeren" (see <see cref="NativePage.Chooser"/>).</summary>
    public const string ChooserPath = "chooser";

    /// <summary>The app's path for a member's profile (see <see cref="NativePage.UserProfile"/>).</summary>
    public static string UserProfilePath(string userId) => $"users/{Uri.EscapeDataString(userId)}";

    private static string? QueryValue(string query, string name)
    {
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=');
            var key = equals >= 0 ? pair[..equals] : pair;
            if (string.Equals(Uri.UnescapeDataString(key), name, StringComparison.OrdinalIgnoreCase))
            {
                // A bare flag (?new) counts as set.
                return equals >= 0 ? NullIfEmpty(Uri.UnescapeDataString(pair[(equals + 1)..])) : "";
            }
        }
        return null;
    }

    private static string? GuidOrNull(string? value) => Guid.TryParse(value, out _) ? value : null;

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    /// <summary>The path segments (the first lower-cased) and the raw query; absolute URLs and fragments are accepted.</summary>
    private static (string[] Segments, string Query) Split(string path)
    {
        var value = path.Trim();
        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute) && absolute.Scheme is "http" or "https")
        {
            value = absolute.PathAndQuery;
        }
        var hash = value.IndexOf('#');
        if (hash >= 0)
        {
            value = value[..hash];
        }
        var question = value.IndexOf('?');
        var query = question >= 0 ? value[(question + 1)..] : "";
        var route = question >= 0 ? value[..question] : value;
        // Route names are case-insensitive; ids keep their case (user ids are case-sensitive strings).
        var segments = route.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select((s, i) => i == 0 ? s.ToLowerInvariant() : Uri.UnescapeDataString(s))
            .ToArray();
        return (segments, query);
    }
}
