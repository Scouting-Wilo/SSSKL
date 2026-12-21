using SSSKL.Application.Util;

namespace SSSKL.Application.Features.Events;

/// <summary>
/// "Herhalen": a repeating event is created as separate events, one per date, each with the same details. The dates
/// follow the club's wall clock (<see cref="DutchTime"/>), so an evening at 20:00 stays at 20:00 across the change to
/// and from summer time.
/// </summary>
public static class EventRecurrence
{
    public const string Weekly = "weekly";
    public const string Biweekly = "biweekly";
    public const string Monthly = "monthly";

    /// <summary>The last repeat may lie at most this long after the first event.</summary>
    public const int MaxMonths = 12;

    public static bool IsRepeat(string? repeat) => !string.IsNullOrWhiteSpace(repeat) && !IsNone(repeat);

    public static bool IsNone(string? repeat) =>
        string.IsNullOrWhiteSpace(repeat) || repeat.Equals("none", StringComparison.OrdinalIgnoreCase);

    public static bool IsKnown(string? repeat) =>
        IsNone(repeat) || repeat!.ToLowerInvariant() is Weekly or Biweekly or Monthly;

    /// <summary>The club's calendar day of <paramref name="until"/> (a date picked in a form).</summary>
    public static DateOnly UntilDay(DateTime until) => until.Kind == DateTimeKind.Unspecified
        ? DateOnly.FromDateTime(until)
        : DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(until.ToUniversalTime(), DutchTime.Zone));

    /// <summary>The club's calendar day an event starting at <paramref name="start"/> (UTC) falls on.</summary>
    public static DateOnly StartDay(DateTime start) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(AsUtc(start), DutchTime.Zone));

    /// <summary>
    /// How far each event lies after the first: <see cref="TimeSpan.Zero"/> for the first, then one entry per repeat
    /// whose club day is on or before <paramref name="until"/>.
    /// </summary>
    public static IReadOnlyList<TimeSpan> Offsets(DateTime start, string? repeat, DateOnly until)
    {
        var offsets = new List<TimeSpan> { TimeSpan.Zero };
        if (!IsRepeat(repeat)) return offsets;

        var startUtc = AsUtc(start);
        var wallStart = TimeZoneInfo.ConvertTimeFromUtc(startUtc, DutchTime.Zone);
        var lastAllowed = DateOnly.FromDateTime(wallStart).AddMonths(MaxMonths);
        if (until > lastAllowed) until = lastAllowed;

        for (var i = 1; ; i++)
        {
            var wall = repeat!.ToLowerInvariant() switch
            {
                Weekly => wallStart.AddDays(7.0 * i),
                Biweekly => wallStart.AddDays(14.0 * i),
                // From the first date each time, so the 31st stays the 31st (or the month's last day).
                _ => wallStart.AddMonths(i),
            };
            if (DateOnly.FromDateTime(wall) > until) break;
            offsets.Add(ToUtc(wall) - startUtc);
        }
        return offsets;
    }

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    private static DateTime ToUtc(DateTime wall)
    {
        wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
        // A time skipped by the change to summer time (02:30 on the last Sunday of March) moves an hour on.
        if (DutchTime.Zone.IsInvalidTime(wall)) wall = wall.AddHours(1);
        return TimeZoneInfo.ConvertTimeToUtc(wall, DutchTime.Zone);
    }
}
