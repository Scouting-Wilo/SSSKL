using System.Globalization;

namespace SSSKL.Application.Util;

/// <summary>The club's time zone, for anything grouped by calendar day or month.</summary>
public static class DutchTime
{
    public static TimeZoneInfo Zone { get; } = Find();

    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("nl-NL");

    /// <summary>A UTC time on the club's wall clock.</summary>
    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    /// <summary>"vandaag om 20:00", "morgen om 20:00" or "zaterdag 12 december om 20:00", in Dutch time.</summary>
    public static string DescribeStart(DateTime startUtc, DateTime nowUtc)
    {
        var start = ToLocal(startUtc);
        var today = ToLocal(nowUtc).Date;
        var day = start.Date == today ? "vandaag" : start.Date == today.AddDays(1) ? "morgen" : start.ToString("dddd d MMMM", Culture);
        return $"{day} om {start:HH:mm}";
    }

    /// <summary>Midnight at the start of a club day, in UTC.</summary>
    public static DateTime StartOfDayUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), Zone);

    private static TimeZoneInfo Find()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
