using System.Globalization;

namespace SSSKL.Mobile.Core.Widgets;

/// <summary>The next event you said yes to, as the home-screen widget shows it. Times are UTC.</summary>
public sealed record HomeWidgetEvent(Guid Id, string Title, DateTime StartUtc, DateTime EndUtc)
{
    /// <summary>The event's page (a tap on it in the widget).</summary>
    public string Path => $"events/{Id}";
}

/// <summary>
/// What the home-screen widget shows of the signed-in member: the saldo and the next event they said yes to, and when
/// the app last wrote it. The widget does no network calls; the app writes this whenever it refreshes the user or the
/// events (<see cref="HomeWidgetUpdater"/>). Stored as plain strings (<see cref="ToEntries"/>), so the platform side
/// needs no JSON (Native AOT) and stays thin.
/// </summary>
public sealed record HomeWidgetSnapshot(decimal Saldo, DateTime UpdatedUtc, HomeWidgetEvent? NextEvent)
{
    public const string SaldoKey = "saldo";
    public const string UpdatedKey = "updated";
    public const string EventIdKey = "event_id";
    public const string EventTitleKey = "event_title";
    public const string EventStartKey = "event_start";
    public const string EventEndKey = "event_end";

    /// <summary>The snapshot as key/value strings (culture-invariant; times as UTC ticks). No event: no event keys.</summary>
    public IReadOnlyDictionary<string, string> ToEntries()
    {
        var entries = new Dictionary<string, string>
        {
            [SaldoKey] = Saldo.ToString(CultureInfo.InvariantCulture),
            [UpdatedKey] = Ticks(UpdatedUtc),
        };
        if (NextEvent is { } next)
        {
            entries[EventIdKey] = next.Id.ToString("D");
            entries[EventTitleKey] = next.Title;
            entries[EventStartKey] = Ticks(next.StartUtc);
            entries[EventEndKey] = Ticks(next.EndUtc);
        }
        return entries;
    }

    /// <summary>Reads what <see cref="ToEntries"/> wrote; null when nothing (or something unreadable) is stored.</summary>
    public static HomeWidgetSnapshot? FromEntries(Func<string, string?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        if (!decimal.TryParse(get(SaldoKey), NumberStyles.Number, CultureInfo.InvariantCulture, out var saldo)
            || ParseTicks(get(UpdatedKey)) is not { } updated)
        {
            return null;
        }
        HomeWidgetEvent? next = null;
        if (Guid.TryParse(get(EventIdKey), out var id)
            && get(EventTitleKey) is { } title
            && ParseTicks(get(EventStartKey)) is { } start
            && ParseTicks(get(EventEndKey)) is { } end)
        {
            next = new HomeWidgetEvent(id, title, start, end);
        }
        return new HomeWidgetSnapshot(saldo, updated, next);
    }

    private static string Ticks(DateTime value) => AsUtc(value).Ticks.ToString(CultureInfo.InvariantCulture);

    private static DateTime? ParseTicks(string? value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks)
        && ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks
            ? new DateTime(ticks, DateTimeKind.Utc)
            : null;

    /// <summary>API times are UTC, usually sent without an offset.</summary>
    internal static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => value
    };
}

/// <summary>The home-screen widget (the Android App Widget, the iOS WidgetKit extension in Mobile/SSSKL.Mobile.Widget).</summary>
/// <remarks>
/// Implementations report a platform failure (a launcher or storage error) as <see cref="InvalidOperationException"/>,
/// so callers catch that one type.
/// </remarks>
public interface IHomeWidget
{
    /// <summary>Stores the snapshot where the widget reads it and asks the widget to redraw.</summary>
    void Save(HomeWidgetSnapshot snapshot);

    /// <summary>Signed out: removes the snapshot; the widget asks to sign in in the app.</summary>
    void Clear();
}
