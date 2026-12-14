using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using SSSKL.Infrastructure.Services.Push;

namespace SSSKL.Infrastructure.Test.Services.Push;

[TestClass]
public class ApnsPushSenderTests
{
    private ECDsa _key = null!;
    private FakeTimeProvider _time = null!;
    private StubHandler _handler = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Init()
    {
        _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        _time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        _handler = new StubHandler();
    }

    [TestCleanup]
    public void Cleanup() => _key.Dispose();

    private ApnsPushSender CreateSut(bool sandbox = false, string? privateKey = null)
    {
        var options = Options.Create(new PushOptions
        {
            Apns = new ApnsOptions
            {
                KeyId = "KEY1234567",
                TeamId = "TEAM123456",
                BundleId = "nl.scoutingwilo.ssskl",
                PrivateKey = privateKey ?? _key.ExportPkcs8PrivateKeyPem(),
                UseSandbox = sandbox
            }
        });
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(ApnsPushSender.HttpClientName).Returns(_ => new HttpClient(_handler, disposeHandler: false));
        return new ApnsPushSender(factory, options, _time, NullLogger<ApnsPushSender>.Instance);
    }

    [TestMethod]
    public void IsConfigured_NeedsKeyTeamAndPrivateKey()
    {
        CreateSut().IsConfigured.Should().BeTrue();
        new ApnsOptions { KeyId = "k", TeamId = "t" }.IsConfigured.Should().BeFalse();
        new ApnsOptions().IsConfigured.Should().BeFalse();
    }

    [TestMethod]
    public void ProviderToken_IsAValidEs256Jwt_AndIsReusedFor50Minutes()
    {
        var sut = CreateSut();

        var jwt = sut.GetProviderToken();
        var parts = jwt.Split('.');
        parts.Should().HaveCount(3);
        var header = JsonElement.Parse(FromBase64Url(parts[0]));
        header.GetProperty("alg").GetString().Should().Be("ES256");
        header.GetProperty("kid").GetString().Should().Be("KEY1234567");
        var claims = JsonElement.Parse(FromBase64Url(parts[1]));
        claims.GetProperty("iss").GetString().Should().Be("TEAM123456");
        claims.GetProperty("iat").GetInt64().Should().Be(_time.GetUtcNow().ToUnixTimeSeconds());
        _key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), FromBase64Url(parts[2]), HashAlgorithmName.SHA256)
            .Should().BeTrue();

        _time.Advance(TimeSpan.FromMinutes(49));
        sut.GetProviderToken().Should().Be(jwt);
        _time.Advance(TimeSpan.FromMinutes(2));
        sut.GetProviderToken().Should().NotBe(jwt);
    }

    [TestMethod]
    public async Task Send_PostsToEachDevice_AndReturnsRejectedTokens()
    {
        _handler.Respond = request => request.RequestUri!.AbsolutePath switch
        {
            "/3/device/gone" => new HttpResponseMessage(HttpStatusCode.Gone),
            "/3/device/bad" => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("{\"reason\":\"BadDeviceToken\"}") },
            "/3/device/busy" => new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Content = new StringContent("{\"reason\":\"TooManyRequests\"}") },
            _ => new HttpResponseMessage(HttpStatusCode.OK)
        };
        var sut = CreateSut();

        var rejected = await sut.SendAsync(["ok", "gone", "bad", "busy"], new NativePushMessage("Titel", "Tekst", "/events/1"), TestContext.CancellationToken);

        rejected.Should().BeEquivalentTo(["gone", "bad"]);
        _handler.Requests.Should().HaveCount(4);
        var first = _handler.Requests[0];
        first.Uri.Should().Be("https://api.push.apple.com/3/device/ok");
        first.Headers["apns-topic"].Should().Be("nl.scoutingwilo.ssskl");
        first.Headers["apns-push-type"].Should().Be("alert");
        first.Authorization.Should().StartWith("bearer ");
        var body = JsonElement.Parse(first.Body);
        body.GetProperty("aps").GetProperty("alert").GetProperty("title").GetString().Should().Be("Titel");
        body.GetProperty("url").GetString().Should().Be("/events/1");
    }

    [TestMethod]
    public async Task Send_Sandbox_UsesDevelopmentGateway()
    {
        var sut = CreateSut(sandbox: true);

        await sut.SendAsync(["t"], new NativePushMessage("T", "B", null), TestContext.CancellationToken);

        _handler.Requests.Single().Uri.Should().StartWith("https://api.sandbox.push.apple.com/3/device/");
        JsonElement.Parse(_handler.Requests.Single().Body).TryGetProperty("url", out _).Should().BeFalse();
    }

    private static byte[] FromBase64Url(string value)
    {
        var s = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }

    private sealed record SeenRequest(string Uri, string? Authorization, Dictionary<string, string> Headers, string Body);

    private sealed class StubHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.OK);
        public List<SeenRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new SeenRequest(
                request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(),
                request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value)),
                await request.Content!.ReadAsStringAsync(cancellationToken)));
            return Respond(request);
        }
    }
}
