using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Navigation;

namespace SSSKL.Mobile.Test.Core.Navigation;

[TestClass]
public class AppLinksTests
{
    private readonly AppLinks _sut = new(new AppEndpoints(new Uri("https://ssskl.scoutingwilo.nl"), new Uri("https://ssskl.scoutingwilo.nl")));

    [TestMethod]
    [DataRow("https://ssskl.scoutingwilo.nl/events/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "/events/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [DataRow("https://SSSKL.scoutingwilo.nl/stats?userId=abc", "/stats?userId=abc")]
    [DataRow("https://ssskl.scoutingwilo.nl/", "/")]
    [DataRow("https://ssskl.scoutingwilo.nl/share/events/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "/events/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [DataRow("https://ssskl.scoutingwilo.nl/api/share/events/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "/events/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    public void PathFor_SiteLinks_GiveTheSpaPath(string link, string path) =>
        _sut.PathFor(new Uri(link)).Should().Be(path);

    [TestMethod]
    [DataRow("https://example.com/events")]
    [DataRow("https://ssskl.scoutingwilo.nl/api/v1/Events/1/calendar")]
    [DataRow("https://ssskl.scoutingwilo.nl/hubs/livemetrics")]
    [DataRow("https://ssskl.scoutingwilo.nl/share/events/")]
    [DataRow("https://ssskl.scoutingwilo.nl/api/share/events/")]
    [DataRow("https://ssskl.scoutingwilo.nl/api/share/events/1/x")]
    [DataRow("https://ssskl.scoutingwilo.nl/.well-known/assetlinks.json")]
    [DataRow("webcal://ssskl.scoutingwilo.nl/events")]
    public void PathFor_OtherLinks_AreLeftAlone(string link) =>
        _sut.PathFor(new Uri(link)).Should().BeNull();

    [TestMethod]
    public void PathFor_NoLink_IsNull() =>
        _sut.PathFor(null).Should().BeNull();

    [TestMethod]
    public void Offer_KeepsTheNewestLinkUntilTaken()
    {
        _sut.Offer(new Uri("https://ssskl.scoutingwilo.nl/events")).Should().BeTrue();
        _sut.Offer(new Uri("https://ssskl.scoutingwilo.nl/quotes")).Should().BeTrue();
        _sut.Offer(new Uri("https://example.com/x")).Should().BeFalse();

        _sut.TakePending().Should().Be("/quotes");
        _sut.TakePending().Should().BeNull();
    }

    [TestMethod]
    public void HandledPrefixes_AllOpenNatively() =>
        AppLinks.HandledPrefixes.Should().OnlyContain(prefix => NativeRoutes.Resolve(prefix) != null);

    [TestMethod]
    public void HandledPrefixes_MatchTheSiteAndTheManifests()
    {
        var root = RepoRoot();

        var aasa = JsonDocument.Parse(File.ReadAllText(Path.Join(root, "Frontend", "public", ".well-known", "apple-app-site-association")));
        var components = aasa.RootElement.GetProperty("applinks").GetProperty("details")[0].GetProperty("components")
            .EnumerateArray().Select(c => c.GetProperty("/").GetString()).ToList();
        components.Should().BeEquivalentTo(AppLinks.HandledPrefixes.SelectMany(p => new[] { p, p + "/*" }).Concat(AppLinks.SharedEventPrefixes.Select(p => p + "*")));

        var activity = File.ReadAllText(Path.Join(root, "Mobile", "SSSKL.Mobile", "Platforms", "Android", "MainActivity.cs"));
        foreach (var prefix in AppLinks.HandledPrefixes)
        {
            activity.Should().Contain($"\"{prefix}\"");
        }
        foreach (var prefix in AppLinks.SharedEventPrefixes)
        {
            activity.Should().Contain($"\"{prefix}\"");
        }

        File.ReadAllText(Path.Join(root, "Mobile", "SSSKL.Mobile", "Platforms", "iOS", "Device.entitlements"))
            .Should().Contain("applinks:ssskl.scoutingwilo.nl");
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Join(dir.FullName, "Frontend", "public", ".well-known")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("Repository root not found");
    }
}
