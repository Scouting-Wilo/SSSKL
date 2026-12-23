using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events.Calendar;

/// <summary>Writes events as an iCalendar (RFC 5545) document, for "add to calendar" and the calendar feed.</summary>
public static partial class IcsCalendar
{
    public const string ContentType = "text/calendar; charset=utf-8";

    /// <summary>Writes the events as an iCalendar (RFC 5545) document.</summary>
    /// <param name="websiteUrl">The SPA's origin (e.g. https://ssskl.scoutingwilo.nl), for each event's link; null leaves links out.</param>
    /// <param name="name">The calendar's name, shown by calendar apps that subscribe to a feed; null for a single-event download.</param>
    /// <param name="birthdays">Members whose birthday (day and month) is added as a yearly all-day entry.</param>
    public static string Write(IEnumerable<Event> events, string? websiteUrl, DateTime utcNow, string? name = null,
        IEnumerable<ApplicationUser>? birthdays = null)
    {
        var sb = new StringBuilder();
        AppendLine(sb, "BEGIN:VCALENDAR");
        AppendLine(sb, "VERSION:2.0");
        AppendLine(sb, "PRODID:-//Scouting Wilo//SSSKL//NL");
        AppendLine(sb, "CALSCALE:GREGORIAN");
        AppendLine(sb, "METHOD:PUBLISH");
        if (name != null)
        {
            AppendLine(sb, "X-WR-CALNAME:" + Escape(name));
            AppendLine(sb, "X-PUBLISHED-TTL:PT1H");
            AppendLine(sb, "REFRESH-INTERVAL;VALUE=DURATION:PT1H");
        }

        foreach (var e in events)
        {
            AppendEvent(sb, e, websiteUrl, utcNow);
        }

        foreach (var member in birthdays ?? [])
        {
            AppendBirthday(sb, member, utcNow);
        }

        AppendLine(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    private static void AppendEvent(StringBuilder sb, Event e, string? websiteUrl, DateTime utcNow)
    {
        var url = string.IsNullOrEmpty(websiteUrl) ? null : $"{websiteUrl.TrimEnd('/')}/events/{e.Id}";
        var description = HtmlToText(e.Description);
        if (url != null)
        {
            description = string.IsNullOrEmpty(description) ? url : $"{description}\n\n{url}";
        }

        AppendLine(sb, "BEGIN:VEVENT");
        AppendLine(sb, $"UID:{e.Id}@ssskl");
        AppendLine(sb, "DTSTAMP:" + FormatUtc(utcNow));
        AppendLine(sb, "DTSTART:" + FormatUtc(e.StartDateTime));
        AppendLine(sb, "DTEND:" + FormatUtc(e.EndDateTime < e.StartDateTime ? e.StartDateTime : e.EndDateTime));
        AppendLine(sb, "SUMMARY:" + Escape(e.Title));
        if (!string.IsNullOrWhiteSpace(description))
            AppendLine(sb, "DESCRIPTION:" + Escape(description));
        if (!string.IsNullOrWhiteSpace(e.LocationName))
            AppendLine(sb, "LOCATION:" + Escape(e.LocationName));
        if (e is { Latitude: { } lat, Longitude: { } lon })
            AppendLine(sb, string.Create(CultureInfo.InvariantCulture, $"GEO:{lat:0.######};{lon:0.######}"));
        if (url != null)
            AppendLine(sb, "URL:" + url);
        AppendLine(sb, "END:VEVENT");
    }

    /// <summary>
    /// A yearly all-day entry from a leap year, so 29 February exists; calendar apps then show a 29 February
    /// birthday only in leap years.
    /// </summary>
    private static void AppendBirthday(StringBuilder sb, ApplicationUser member, DateTime utcNow)
    {
        if (member is not { BirthdayMonth: { } month, BirthdayDay: { } day }) return;
        var start = new DateOnly(2000, month, day);
        AppendLine(sb, "BEGIN:VEVENT");
        AppendLine(sb, $"UID:birthday-{member.Id}@ssskl");
        AppendLine(sb, "DTSTAMP:" + FormatUtc(utcNow));
        AppendLine(sb, "DTSTART;VALUE=DATE:" + start.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        AppendLine(sb, "DTEND;VALUE=DATE:" + start.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        AppendLine(sb, "RRULE:FREQ=YEARLY");
        AppendLine(sb, "SUMMARY:" + Escape($"{member.FullName} jarig"));
        AppendLine(sb, "TRANSP:TRANSPARENT");
        AppendLine(sb, "END:VEVENT");
    }

    private static string FormatUtc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
    }

    /// <summary>Escapes a TEXT value (RFC 5545 3.3.11).</summary>
    internal static string Escape(string value) =>
        value.Replace("\\", "\\\\")
            .Replace(";", "\\;")
            .Replace(",", "\\,")
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Replace("\n", "\\n");

    /// <summary>Plain text of the rich-text description, keeping paragraph and line breaks.</summary>
    internal static string HtmlToText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;

        var text = BlockEnd().Replace(html, "\n");
        text = Tag().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text);
        text = BlankLines().Replace(text, "\n\n");
        return text.Trim();
    }

    /// <summary>Appends a content line, folded at 75 octets (RFC 5545 3.1), with CRLF.</summary>
    private static void AppendLine(StringBuilder sb, string line)
    {
        const int maxOctets = 75;
        var octets = 0;
        Span<char> utf16 = stackalloc char[2];
        foreach (var rune in line.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;
            if (octets + size > maxOctets)
            {
                sb.Append("\r\n ");
                octets = 1;
            }
            sb.Append(utf16[..rune.EncodeToUtf16(utf16)]);
            octets += size;
        }
        sb.Append("\r\n");
    }

    [GeneratedRegex(@"<br\s*/?>|</(p|div|li|h[1-6])>", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BlockEnd();

    [GeneratedRegex("<[^>]*>", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\n\s*\n+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BlankLines();
}
