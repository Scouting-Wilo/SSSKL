namespace SSSKL.Web.Services;

/// <summary>
/// Recognises the bots that fetch a link to show its preview (WhatsApp, Facebook, Signal, Telegram, Slack, ...).
/// They don't run JavaScript, so they get a page with the Open Graph tags; people get the SPA.
/// </summary>
public static class LinkPreviewCrawlers
{
    // WhatsApp sends "WhatsApp/2.x"; iMessage sends "facebookexternalhit ... Twitterbot"; the generic words catch
    // the many smaller ones (Discordbot, LinkedInBot, Slackbot-LinkExpanding, SkypeUriPreview, Mastodon, ...).
    private static readonly string[] Tokens =
    [
        "whatsapp", "facebookexternalhit", "facebot", "meta-externalagent", "twitterbot", "telegrambot", "signal",
        "slack", "discord", "linkedin", "skype", "pinterest", "redditbot", "embedly", "mastodon",
        "iframely", "vkshare", "outbrain", "applebot", "googlebot", "bingbot", "yandex", "duckduckbot",
        "bot", "crawler", "spider", "preview", "fetcher", "scraper"
    ];

    public static bool IsCrawler(string? userAgent) =>
        !string.IsNullOrWhiteSpace(userAgent)
        && Tokens.Any(token => userAgent.Contains(token, StringComparison.OrdinalIgnoreCase));
}
