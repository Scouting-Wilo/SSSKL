using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Services;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Services;

[TestClass]
public class GooglePlaceSearchTests : RepositoryTest
{
    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void TestInitialize() => InitializeDatabase();

    [TestCleanup]
    public void TestCleanup()
    {
        _http?.Dispose();
        _cache?.Dispose();
        _settings?.Dispose();
        CleanupDatabase();
    }

    private HttpClient? _http;
    private MemoryCache? _cache;
    private GlobalSettingsCache? _settings;

    private void SetSiteKey(string value)
    {
        using var context = new ApplicationDbContext(GetOptions());
        context.GlobalSetting.Add(new GlobalSetting { Key = GooglePlaceSearch.SiteKeySetting, Value = value, UpdatedOn = DateTime.UtcNow });
        context.SaveChanges();
    }

    private const string Response = """
        {"places":[
          {"displayName":{"text":"Scoutinggebouw De Wilo","languageCode":"nl"},"formattedAddress":"Hoofdstraat 1, 3500 AA Utrecht, Nederland",
           "location":{"latitude":52.0907,"longitude":5.1214}},
          {"displayName":{"text":"Dorpsweg 12, Maarssen"},"formattedAddress":"Dorpsweg 12, Maarssen","location":{"latitude":52.1,"longitude":5.2}},
          {"displayName":{"text":"Zonder locatie"},"formattedAddress":"Ergens"},
          {"formattedAddress":"Zonder naam","location":{"latitude":52.3,"longitude":5.3}},
          {"displayName":{"text":"Scoutinggebouw De Wilo"},"formattedAddress":"Hoofdstraat 1, 3500 AA Utrecht, Nederland",
           "location":{"latitude":52.0907,"longitude":5.1214}}
        ]}
        """;

    private readonly List<HttpRequestMessage> _requests = [];
    private readonly List<string> _bodies = [];
    private HttpStatusCode _status = HttpStatusCode.OK;
    private string _body = Response;

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request);
    }

    private GooglePlaceSearch Sut(string? apiKey = "server-key")
    {
        var handler = new StubHandler(async request =>
        {
            _requests.Add(request);
            _bodies.Add(await request.Content!.ReadAsStringAsync(TestContext.CancellationToken));
            return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
        });
        _http?.Dispose();
        _cache?.Dispose();
        _settings?.Dispose();
        _http = new HttpClient(handler);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _settings = TestGlobalSettingsCache.Create(GetOptions());
        return new GooglePlaceSearch(_http, _settings, _cache,
            Options.Create(new PlaceSearchOptions { GoogleApiKey = apiKey, WebsiteDomain = "ssskl.test" }), NullLogger<GooglePlaceSearch>.Instance);
    }

    [TestMethod]
    public async Task SearchAsync_MapsPlaces()
    {
        // Act
        var places = await Sut().SearchAsync("wilo utrecht", 6, TestContext.CancellationToken);

        // Assert
        places.Should().Equal(
            new PlaceDto("Scoutinggebouw De Wilo", "Hoofdstraat 1, 3500 AA Utrecht, Nederland", 52.0907, 5.1214),
            new PlaceDto("Dorpsweg 12, Maarssen", null, 52.1, 5.2));
    }

    [TestMethod]
    public async Task SearchAsync_SendsTheQueryWithKeyFieldMaskAndBias()
    {
        // Act
        await Sut().SearchAsync("wilo utrecht", 6, TestContext.CancellationToken);

        // Assert
        var request = _requests.Should().ContainSingle().Subject;
        request.RequestUri.Should().Be(new Uri(GooglePlaceSearch.TextSearchUrl));
        request.Headers.GetValues("X-Goog-Api-Key").Should().Equal("server-key");
        request.Headers.GetValues("X-Goog-FieldMask").Should().Equal("places.displayName,places.formattedAddress,places.location");
        _bodies[0].Should().Contain("\"textQuery\":\"wilo utrecht\"").And.Contain("\"pageSize\":6")
            .And.Contain("\"languageCode\":\"nl\"").And.Contain("\"latitude\":52.2");
    }

    [TestMethod]
    public async Task SearchAsync_CachesAnswers()
    {
        // Arrange
        var sut = Sut();

        // Act
        await sut.SearchAsync("Wilo", 6, TestContext.CancellationToken);
        var again = await sut.SearchAsync("wilo", 6, TestContext.CancellationToken);

        // Assert
        again.Should().HaveCount(2);
        _requests.Should().ContainSingle();
    }

    [TestMethod]
    public async Task SearchAsync_WithoutServerKey_UsesTheSiteKeyAsTheSite()
    {
        // Arrange
        SetSiteKey(" browser-key ");

        // Act
        await Sut(apiKey: null).SearchAsync("wilo", 6, TestContext.CancellationToken);

        // Assert
        var request = _requests.Should().ContainSingle().Subject;
        request.Headers.GetValues("X-Goog-Api-Key").Should().Equal("browser-key");
        request.Headers.Referrer.Should().Be(new Uri("https://ssskl.test/"));
    }

    [TestMethod]
    public async Task SearchAsync_WithServerKey_SendsNoReferrer()
    {
        // Arrange
        SetSiteKey("browser-key");

        // Act
        await Sut().SearchAsync("wilo", 6, TestContext.CancellationToken);

        // Assert
        var request = _requests.Should().ContainSingle().Subject;
        request.Headers.GetValues("X-Goog-Api-Key").Should().Equal("server-key");
        request.Headers.Referrer.Should().BeNull();
    }

    [TestMethod]
    [DataRow("ssskl.scoutingwilo.nl", "https://ssskl.scoutingwilo.nl/")]
    [DataRow("localhost:4200/", "http://localhost:4200/")]
    [DataRow("https://example.test", "https://example.test/")]
    public void SiteUri_MakesAnAddress(string domain, string expected) =>
        GooglePlaceSearch.SiteUri(domain).Should().Be(new Uri(expected));

    [TestMethod]
    public async Task SearchAsync_WithoutKey_CallsNothing()
    {
        // Act
        var places = await Sut(apiKey: " ").SearchAsync("wilo", 6, TestContext.CancellationToken);

        // Assert
        places.Should().BeEmpty();
        _requests.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SearchAsync_Refused_ReturnsNothing()
    {
        // Arrange
        _status = HttpStatusCode.Forbidden;

        // Act
        var places = await Sut().SearchAsync("wilo", 6, TestContext.CancellationToken);

        // Assert
        places.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SearchAsync_BadJson_ReturnsNothingAndDoesNotCache()
    {
        // Arrange
        _body = "<html>";
        var sut = Sut();

        // Act
        var places = await sut.SearchAsync("wilo", 6, TestContext.CancellationToken);
        _body = Response;
        var later = await sut.SearchAsync("wilo", 6, TestContext.CancellationToken);

        // Assert
        places.Should().BeEmpty();
        later.Should().HaveCount(2);
    }

    [TestMethod]
    public async Task SearchAsync_NoPlaces_ReturnsNothing()
    {
        // Arrange
        _body = "{}";

        // Act
        var places = await Sut().SearchAsync("wilo", 6, TestContext.CancellationToken);

        // Assert
        places.Should().BeEmpty();
    }
}
