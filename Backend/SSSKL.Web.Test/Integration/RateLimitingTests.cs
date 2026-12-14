using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class RateLimitingTests
{
    public TestContext TestContext { get; set; } = null!;

    // Production limits: the shared factory raises them for every other test.
    private static SssklWebApplicationFactory CreateFactory() =>
        new SssklWebApplicationFactory()
            .WithSetting("RateLimiting:SignInPermitLimit", "30")
            .WithSetting("RateLimiting:EmailPermitLimit", "10");

    [TestMethod]
    public async Task ForgotPassword_AfterLimit_Returns429WithRetryAfter()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        for (var i = 0; i < 10; i++)
        {
            var ok = await client.PostAsJsonAsync("/api/v1/identity/forgotPassword", new { email = "nobody@example.com" }, TestContext.CancellationToken);
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests, ok.StatusCode, $"request {i + 1} was limited");
        }

        var limited = await client.PostAsJsonAsync("/api/v1/identity/forgotPassword", new { email = "nobody@example.com" }, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.IsTrue(limited.Headers.Contains("Retry-After"));
    }

    [TestMethod]
    public async Task Writes_AfterThePerUserLimit_Return429WithRetryAfter()
    {
        await using var factory = new SssklWebApplicationFactory().WithSetting("RateLimiting:WritePermitLimit", "60");
        var helper = new Helper(factory, TestContext);
        var client = await helper.LoginAsNewUserAsync(SSSKL.Domain.Constants.Roles.User);
        var other = await helper.LoginAsNewUserAsync(SSSKL.Domain.Constants.Roles.User);

        for (var i = 0; i < 60; i++)
        {
            var ok = await client.PostAsync("/api/v1/notifications/read-all", null, TestContext.CancellationToken);
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests, ok.StatusCode, $"write {i + 1} was limited");
        }

        var limited = await client.PostAsync("/api/v1/notifications/read-all", null, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.IsTrue(limited.Headers.Contains("Retry-After"));

        // Reads and other users are not affected.
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/v1/notifications/unread-count", TestContext.CancellationToken)).StatusCode);
        Assert.AreNotEqual(HttpStatusCode.TooManyRequests,
            (await other.PostAsync("/api/v1/notifications/read-all", null, TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task KioskAccounts_GetAHigherWriteLimit()
    {
        await using var factory = new SssklWebApplicationFactory()
            .WithSetting("RateLimiting:WritePermitLimit", "2")
            .WithSetting("RateLimiting:KioskWritePermitLimit", "5");
        var helper = new Helper(factory, TestContext);
        var kiosk = await helper.LoginAsNewUserAsync(SSSKL.Domain.Constants.Roles.Kiosk);

        for (var i = 0; i < 5; i++)
        {
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests,
                (await kiosk.PostAsync("/api/v1/notifications/read-all", null, TestContext.CancellationToken)).StatusCode, $"write {i + 1} was limited");
        }
        Assert.AreEqual(HttpStatusCode.TooManyRequests,
            (await kiosk.PostAsync("/api/v1/notifications/read-all", null, TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    public async Task PlaceSearch_HasItsOwnPerUserLimit_AndNeedsSigningIn()
    {
        await using var factory = new SssklWebApplicationFactory().WithSetting("RateLimiting:PlacesPermitLimit", "2");
        var helper = new Helper(factory, TestContext);
        var client = await helper.LoginAsNewUserAsync(SSSKL.Domain.Constants.Roles.User);

        Assert.AreEqual(HttpStatusCode.Unauthorized,
            (await factory.CreateClient().GetAsync("/api/v1/events/places?query=Wilo", TestContext.CancellationToken)).StatusCode);
        for (var i = 0; i < 2; i++)
        {
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests,
                (await client.GetAsync("/api/v1/events/places?query=Wilo", TestContext.CancellationToken)).StatusCode);
        }
        Assert.AreEqual(HttpStatusCode.TooManyRequests,
            (await client.GetAsync("/api/v1/events/places?query=Wilo", TestContext.CancellationToken)).StatusCode);
    }

    // RateLimitingTests creates a factory per test, so it borrows the base class helpers through this wrapper.
    private sealed class Helper(SssklWebApplicationFactory factory, TestContext context) : IntegrationTestBase
    {
        protected override SssklWebApplicationFactory Factory => factory;

        public async Task<HttpClient> LoginAsNewUserAsync(string role)
        {
            TestContext = context;
            var (client, _) = await CreateAuthenticatedClientAsync(role);
            return client;
        }
    }

    [TestMethod]
    public async Task UnlistedEndpoints_AreNotLimited()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        for (var i = 0; i < 40; i++)
        {
            var response = await client.GetAsync("/healthz", TestContext.CancellationToken);
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
    }

    [TestMethod]
    public async Task Login_RespectsConfiguredLimit()
    {
        await using var factory = new SssklWebApplicationFactory().WithSetting("RateLimiting:SignInPermitLimit", "3");
        var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/identity/login", new { userName = "nobody", password = "wrong" }, TestContext.CancellationToken);
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests, response.StatusCode, $"request {i + 1} was limited");
        }

        var limited = await client.PostAsJsonAsync("/api/v1/identity/login", new { userName = "nobody", password = "wrong" }, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [TestMethod]
    public async Task TrailingSlashes_ShareTheLimitOfThePath()
    {
        // Routing sends /login/ to the same endpoint as /login, so it must not get a limit of its own (or none).
        await using var factory = new SssklWebApplicationFactory()
            .WithSetting("RateLimiting:SignInPermitLimit", "2")
            .WithSetting("RateLimiting:EmailPermitLimit", "2");
        var client = factory.CreateClient();
        var login = new { userName = "nobody", password = "wrong" };

        Assert.AreNotEqual(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/v1/identity/login", login, TestContext.CancellationToken)).StatusCode);
        Assert.AreNotEqual(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/v1/identity/login/", login, TestContext.CancellationToken)).StatusCode);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/v1/identity/login//", login, TestContext.CancellationToken)).StatusCode);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/v1/identity/LOGIN/", login, TestContext.CancellationToken)).StatusCode);

        var email = new { email = "nobody@example.com" };
        for (var i = 0; i < 2; i++)
        {
            Assert.AreNotEqual(HttpStatusCode.TooManyRequests,
                (await client.PostAsJsonAsync("/api/v1/identity/forgotPassword/", email, TestContext.CancellationToken)).StatusCode, $"request {i + 1} was limited");
        }
        Assert.AreEqual(HttpStatusCode.TooManyRequests,
            (await client.PostAsJsonAsync("/api/v1/identity/forgotPassword/", email, TestContext.CancellationToken)).StatusCode);
    }

    [TestMethod]
    [DataRow("/api/v1/identity/login/", "/api/v1/identity/login")]
    [DataRow("/api/v1/identity/login///", "/api/v1/identity/login")]
    [DataRow("/api/v1/identity/login", "/api/v1/identity/login")]
    [DataRow("/", "/")]
    [DataRow("//", "/")]
    public void Normalize_DropsTrailingSlashes(string path, string expected)
    {
        Assert.AreEqual(expected, SSSKL.Web.Registrations.RateLimitingRegistrations.Normalize(new PathString(path)).Value);
    }
}
