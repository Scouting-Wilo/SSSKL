using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SSSKL.Web.Registrations;

namespace SSSKL.Web.Test.Registrations;

[TestClass]
public class AntiforgeryRegistrationsTests
{
    public TestContext TestContext { get; set; } = null!;

    private static async Task<WebApplication> StartAppAsync(CookieSecurePolicy policy)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAntiforgeryRegistrations(policy);
        var app = builder.Build();
        app.UseXsrfTokenCookie(secureCookie: policy == CookieSecurePolicy.Always);
        app.MapGet("/robots933456.txt", () => Results.NotFound());
        app.MapGet("/api/v1/ping", () => "pong");
        await app.StartAsync();
        return app;
    }

    private static HttpClient Client(WebApplication app, string scheme)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri($"{scheme}://localhost/");
        return client;
    }

    private static IEnumerable<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];

    [TestMethod]
    public async Task SecureCookies_PlainHttpProbe_PassesThroughWithoutToken()
    {
        await using var app = await StartAppAsync(CookieSecurePolicy.Always);

        var response = await Client(app, "http").GetAsync("/robots933456.txt", TestContext.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        SetCookies(response).Should().NotContain(c => c.StartsWith("XSRF-TOKEN="));
    }

    [TestMethod]
    public async Task SecureCookies_HttpsRequest_IssuesSecureToken()
    {
        await using var app = await StartAppAsync(CookieSecurePolicy.Always);

        var response = await Client(app, "https").GetAsync("/api/v1/ping", TestContext.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        SetCookies(response).Should().Contain(c => c.StartsWith("XSRF-TOKEN=") && c.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task SameAsRequestCookies_PlainHttpRequest_IssuesToken()
    {
        await using var app = await StartAppAsync(CookieSecurePolicy.SameAsRequest);

        var response = await Client(app, "http").GetAsync("/api/v1/ping", TestContext.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        SetCookies(response).Should().Contain(c => c.StartsWith("XSRF-TOKEN="));
    }
}
