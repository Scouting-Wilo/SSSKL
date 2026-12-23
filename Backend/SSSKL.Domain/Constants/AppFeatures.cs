namespace SSSKL.Domain.Constants;

/// <summary>
/// The main features admins can switch off for everyone (Globale instellingen → Functies), stored as a
/// comma-separated list in <see cref="GlobalSettingsKeys.DisabledFeatures"/>. A switched-off feature disappears
/// from the website and the app, its API answers 404 <c>feature_disabled</c>, and its pushes stop.
/// The names are part of the API (<c>disabledFeatures</c> on <c>GET applicationuser/me</c>): never rename one.
/// </summary>
public static class AppFeatures
{
    /// <summary>Quotes (v1/quote), their votes and comments.</summary>
    public const string Quotes = "quotes";

    /// <summary>Events (v1/events): the agenda, answers, the calendar feed, reminders and the "Vandaag" strip's events.</summary>
    public const string Events = "events";

    /// <summary>Date polls (v1/eventpolls) and their reminders. Off as well while <see cref="Events"/> is off.</summary>
    public const string EventPolls = "eventPolls";

    /// <summary>Saldo transfers between members (v1/saldotransfer).</summary>
    public const string SaldoTransfers = "saldoTransfers";

    /// <summary>Achievements (v1/achievement): no new ones are awarded while it is off.</summary>
    public const string Achievements = "achievements";

    /// <summary>The Jaaroverzicht (v1/yearinreview).</summary>
    public const string YearInReview = "yearInReview";

    /// <summary>Vingeren, the app's finger chooser (app only, no API).</summary>
    public const string Chooser = "chooser";

    /// <summary>Product wishes (v1/productwish): members suggest products for the bar and vote on them.</summary>
    public const string ProductWishes = "productWishes";

    /// <summary>Lootjes trekken (v1/giftdraw): members draw each other's names for presents.</summary>
    public const string GiftDraws = "giftDraws";

    public static readonly IReadOnlyList<string> All =
        [Quotes, Events, EventPolls, SaldoTransfers, Achievements, YearInReview, Chooser, ProductWishes, GiftDraws];

    /// <summary>
    /// The known features in a stored <see cref="GlobalSettingsKeys.DisabledFeatures"/> value, spelled as above.
    /// Unknown names and blanks are ignored, case doesn't matter. Switching events off switches date polls off too.
    /// </summary>
    public static IReadOnlySet<string> Parse(string? value)
    {
        var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(value))
            return disabled;
        foreach (var name in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var known = All.FirstOrDefault(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase));
            if (known != null)
                disabled.Add(known);
        }
        // A poll ends in an event, so polls go with events.
        if (disabled.Contains(Events))
            disabled.Add(EventPolls);
        return disabled;
    }
}
