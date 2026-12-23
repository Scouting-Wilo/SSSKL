using SSSKL.Infrastructure.Hosting;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using SSSKL.Web.Services;

namespace SSSKL.Web.Test.Services;

[TestClass]
public class LinkPreviewCrawlersTests
{
    [TestMethod]
    [DataRow("WhatsApp/2.24.25.79 A")]
    [DataRow("WhatsApp/2.2449.3 i")]
    [DataRow("facebookexternalhit/1.1 (+http://www.facebook.com/externalhit_uatext.php)")]
    [DataRow("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_11_1) AppleWebKit/601.2.4 (KHTML, like Gecko) Version/9.0.1 Safari/601.2.4 facebookexternalhit/1.1 Facebot Twitterbot/1.0")]
    [DataRow("TelegramBot (like TwitterBot)")]
    [DataRow("Slackbot-LinkExpanding 1.0 (+https://api.slack.com/robots)")]
    [DataRow("Mozilla/5.0 (compatible; Discordbot/2.0; +https://discordapp.com)")]
    [DataRow("LinkedInBot/1.0 (compatible; Mozilla/5.0; Apache-HttpClient +http://www.linkedin.com)")]
    [DataRow("Mozilla/5.0 (Windows NT 6.1; WOW64) SkypeUriPreview Preview/0.5")]
    public void IsCrawler_ForLinkPreviewBots_IsTrue(string userAgent) =>
        LinkPreviewCrawlers.IsCrawler(userAgent).Should().BeTrue();

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1")]
    [DataRow("Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36")]
    [DataRow("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0")]
    [DataRow("Mozilla/5.0 (Macintosh; Intel Mac OS X 14.7; rv:133.0) Gecko/20100101 Firefox/133.0")]
    public void IsCrawler_ForBrowsers_IsFalse(string? userAgent) =>
        LinkPreviewCrawlers.IsCrawler(userAgent).Should().BeFalse();

    [TestMethod]
    [DataRow(null, "https://ssskl.scoutingwilo.nl")]
    [DataRow("example.org/", "https://example.org")]
    [DataRow("localhost:4200", "http://localhost:4200")]
    [DataRow("http://intranet.local/", "http://intranet.local")]
    public void SiteUrl_FromWebsiteDomain(string? domain, string expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["WEBSITE_DOMAIN"] = domain })
            .Build();

        SiteUrl.From(configuration).Should().Be(expected);
    }
}
