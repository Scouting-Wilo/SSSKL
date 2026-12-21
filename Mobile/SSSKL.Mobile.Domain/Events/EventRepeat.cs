namespace SSSKL.Mobile.Domain.Events;

/// <summary>
/// "Herhalen" on a new event: the API makes the same event on every date as separate events (the API's
/// EventRecurrence). The app counts the same way to show how many it makes.
/// </summary>
public static class EventRepeat
{
    public const string None = "none";
    public const string Weekly = "weekly";
    public const string Biweekly = "biweekly";
    public const string Monthly = "monthly";

    /// <summary>The last repeat may lie at most this many months after the first event, like the API.</summary>
    public const int MaxMonths = 12;

    /// <summary>
    /// Every start the repeat makes, the first included, on the wall clock: 20:00 stays 20:00 and the 31st becomes the
    /// month's last day.
    /// </summary>
    public static IReadOnlyList<DateTime> Starts(DateTime start, string? repeat, DateOnly until)
    {
        var starts = new List<DateTime> { start };
        if (repeat is not (Weekly or Biweekly or Monthly))
        {
            return starts;
        }
        var cap = DateOnly.FromDateTime(start).AddMonths(MaxMonths);
        if (until > cap)
        {
            until = cap;
        }
        for (var i = 1; ; i++)
        {
            var next = repeat switch
            {
                Weekly => start.AddDays(7.0 * i),
                Biweekly => start.AddDays(14.0 * i),
                _ => start.AddMonths(i),
            };
            if (DateOnly.FromDateTime(next) > until)
            {
                break;
            }
            starts.Add(next);
        }
        return starts;
    }
}
