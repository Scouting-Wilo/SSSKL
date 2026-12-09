using System.Text;
using System.Text.RegularExpressions;
using SSSKL.Application.Features.Events.Calendar;
using SSSKL.Application.Util;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events.Share;

/// <summary>
/// The small HTML page that link-preview crawlers (WhatsApp, Signal, Telegram, Slack, ...) read for an event's
/// share link: they don't run the SPA's JavaScript, so the Open Graph tags have to be in the HTML itself.
/// </summary>
internal static partial class EventSharePage
{
    /// <summary>Longest og:description; WhatsApp shows about two lines of it.</summary>
    internal const int MaxDescriptionLength = 200;

    /// <summary>The site's own preview image (Frontend/public/og/ssskl.jpg), for events without an image.</summary>
    internal const string FallbackImagePath = "/og/ssskl.jpg";

    private const int ImageWidth = 1200;
    private const int ImageHeight = 630;

    private static readonly string[] Days = ["zo", "ma", "di", "wo", "do", "vr", "za"];

    private static readonly string[] Months =
        ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];

    /// <summary>The event's share page, with its Open Graph and Twitter tags.</summary>
    /// <param name="e">The event.</param>
    /// <param name="websiteUrl">The site's origin, without a trailing slash.</param>
    /// <param name="shareUrl">The share link itself (og:url: some crawlers fetch og:url again, and the SPA's page has no event tags).</param>
    public static string Render(Event e, string websiteUrl, string shareUrl)
    {
        var eventUrl = $"{websiteUrl}/events/{e.Id}";
        var imageUrl = e.Image != null
            ? $"{websiteUrl}/api/v1/blob/event/image/{e.Image.Id}/social-preview.jpg"
            : websiteUrl + FallbackImagePath;
        var when = DescribeWhen(e.StartDateTime, e.EndDateTime);
        var description = Describe(e, when);

        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"nl\">\n<head>\n<meta charset=\"utf-8\">\n");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        sb.Append("<meta name=\"robots\" content=\"noindex\">\n");
        Tag(sb, "title", e.Title + " · SSSKL");
        Meta(sb, "name", "description", description);
        sb.Append("<link rel=\"canonical\" href=\"").Append(Encode(eventUrl)).Append("\">\n");
        Meta(sb, "property", "og:site_name", "SSSKL");
        Meta(sb, "property", "og:locale", "nl_NL");
        Meta(sb, "property", "og:type", "website");
        Meta(sb, "property", "og:title", e.Title);
        Meta(sb, "property", "og:description", description);
        Meta(sb, "property", "og:url", shareUrl);
        Meta(sb, "property", "og:image", imageUrl);
        Meta(sb, "property", "og:image:secure_url", imageUrl);
        Meta(sb, "property", "og:image:type", "image/jpeg");
        Meta(sb, "property", "og:image:width", ImageWidth.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Meta(sb, "property", "og:image:height", ImageHeight.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Meta(sb, "property", "og:image:alt", e.Title);
        Meta(sb, "name", "twitter:card", "summary_large_image");
        Meta(sb, "name", "twitter:title", e.Title);
        Meta(sb, "name", "twitter:description", description);
        Meta(sb, "name", "twitter:image", imageUrl);
        Meta(sb, "name", "theme-color", "#34D399");
        sb.Append("</head>\n<body>\n");
        Tag(sb, "h1", e.Title);
        Tag(sb, "p", when);
        if (!string.IsNullOrWhiteSpace(e.LocationName))
            Tag(sb, "p", e.LocationName);
        sb.Append("<p><a href=\"").Append(Encode(eventUrl)).Append("\">Bekijk het evenement op SSSKL</a></p>\n");
        sb.Append("</body>\n</html>\n");
        return sb.ToString();
    }

    /// <summary>"za 14 december 2026, 20:00–23:00 · Clubhuis. First words of the description…"</summary>
    internal static string Describe(Event e, string when)
    {
        var head = string.IsNullOrWhiteSpace(e.LocationName) ? when : $"{when} · {e.LocationName.Trim()}";
        var text = Whitespace().Replace(IcsCalendar.HtmlToText(e.Description), " ").Trim();
        return Truncate(text.Length == 0 ? head : $"{head}. {text}", MaxDescriptionLength);
    }

    /// <summary>
    /// The start in Dutch, in the club's time zone, with the end time on the same day or the end date otherwise.
    /// The names are spelled out here so the text doesn't depend on the server's culture data (the Docker image
    /// may run with invariant globalization).
    /// </summary>
    internal static string DescribeWhen(DateTime startUtc, DateTime endUtc)
    {
        var start = ToDutch(startUtc);
        var end = ToDutch(endUtc < startUtc ? startUtc : endUtc);
        var startText = $"{Date(start)}, {Time(start)}";
        if (end == start) return startText;
        return end.Date == start.Date
            ? $"{startText}–{Time(end)}"
            : $"{startText} t/m {Date(end)}, {Time(end)}";
    }

    internal static string Truncate(string text, int max)
    {
        if (text.Length <= max) return text;
        var cut = text[..(max - 1)];
        var space = cut.LastIndexOf(' ');
        if (space > max / 2) cut = cut[..space];
        return cut.TrimEnd(' ', ',', '.', ';', ':', '-') + "…";
    }

    private static DateTime ToDutch(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : DateTime.SpecifyKind(utc, DateTimeKind.Utc), DutchTime.Zone);

    private static string Date(DateTime d) => $"{Days[(int)d.DayOfWeek]} {d.Day} {Months[d.Month - 1]} {d.Year}";

    private static string Time(DateTime d) => $"{d.Hour:00}:{d.Minute:00}";

    /// <summary>
    /// Escapes the characters that matter in text and quoted attributes; everything else stays as UTF-8 (WebUtility
    /// would write é and · as numeric references, which some preview parsers show as is).
    /// </summary>
    internal static string Encode(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

    private static void Meta(StringBuilder sb, string attribute, string name, string content) =>
        sb.Append("<meta ").Append(attribute).Append("=\"").Append(name).Append("\" content=\"").Append(Encode(content)).Append("\">\n");

    private static void Tag(StringBuilder sb, string tag, string text) =>
        sb.Append('<').Append(tag).Append('>').Append(Encode(text)).Append("</").Append(tag).Append(">\n");

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Whitespace();
}
