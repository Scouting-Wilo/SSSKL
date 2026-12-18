using System.Globalization;
using SSSKL.Application.Util;

namespace SSSKL.Application.Features.YearInReview;

/// <summary>
/// When the Jaaroverzicht is open and which year it covers, from the admin-set go-live day
/// (<c>YearInReviewLiveOn</c>). All days are in the club's time zone.
/// </summary>
public static class YearInReviewSchedule
{
    /// <summary>How long it stays open after going live.</summary>
    public const int OpenDays = 60;

    /// <summary>Orders before this hour count for the evening before (a borrel that runs past midnight).</summary>
    public const int EveningStartsHour = 6;

    public static DateOnly? ParseLiveOn(string? value) =>
        DateOnly.TryParseExact(value?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>A December or January go-live covers the year that just ended (Dec: this year, Jan to Jun: last year).</summary>
    public static int ReviewYear(DateOnly day) => day.Month >= 7 ? day.Year : day.Year - 1;

    public static DateOnly LastDay(DateOnly liveOn) => liveOn.AddDays(OpenDays - 1);

    public static bool IsOpen(DateOnly liveOn, DateOnly today) => today >= liveOn && today <= LastDay(liveOn);

    public static DateOnly Today(DateTime nowUtc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, DutchTime.Zone));

    /// <summary>The year's bounds in UTC: 1 January 00:00 club time up to the next 1 January.</summary>
    public static (DateTime FromUtc, DateTime ToUtc) YearBounds(int year) =>
        (TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), DutchTime.Zone),
         TimeZoneInfo.ConvertTimeToUtc(new DateTime(year + 1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), DutchTime.Zone));

    /// <summary>The evening an order (UTC) belongs to.</summary>
    public static DateOnly Evening(DateTime utc)
    {
        var value = utc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(utc, DateTimeKind.Utc) : utc.ToUniversalTime();
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(value, DutchTime.Zone).AddHours(-EveningStartsHour));
    }

    public static string Format(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
