using SSSKL.Application.Util;

namespace SSSKL.Application.Features.Orders.Export;

/// <summary>The club days an export covers, both inclusive; a null bound means no limit on that side.</summary>
public sealed record OrderCsvExportPeriod(DateOnly? From, DateOnly? To)
{
    public static OrderCsvExportPeriod All { get; } = new(null, null);

    /// <summary>Midnight (club time) at the start of <see cref="From"/>, in UTC.</summary>
    public DateTime? FromUtc => From is { } from ? StartOfDayUtc(from) : null;

    /// <summary>Midnight (club time) after <see cref="To"/>, in UTC: the exclusive upper bound.</summary>
    public DateTime? ToUtc => To is { } to ? StartOfDayUtc(to.AddDays(1)) : null;

    /// <summary><c>Orders_Export_&lt;today&gt;.csv</c> for everything, otherwise the period's days, <c>begin</c>/<c>eind</c> for an open side.</summary>
    public string FileName(DateTime nowUtc)
    {
        if (From is null && To is null)
            return $"Orders_Export_{nowUtc:yyyy-MM-dd}.csv";

        var from = From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "begin";
        var to = To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "eind";
        return $"Orders_Export_{from}_{to}.csv";
    }

    private static DateTime StartOfDayUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), DutchTime.Zone);
}
