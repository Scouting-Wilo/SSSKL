using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>
/// The website signs in with the HttpOnly Identity cookie (the mobile app keeps using bearer tokens):
/// cookie lifetime, CSRF protection of cookie-authenticated requests, the token-to-cookie migration and how
/// fast a changed security stamp ends a cookie session.
/// </summary>
[TestClass]
public class CookieAuthIntegrationTests : IntegrationTestBase
{
    private const string AuthCookie = ".AspNetCore.Identity.Application";

    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    // Validates the security stamp on every request, so "sign out everywhere" ends cookies at once.
    [ClassInitialize]
    public static void Initialize(TestContext _) =>
        _factory = new SssklWebApplicationFactory().WithSetting("Security:SecurityStampValidationInterval", "00:00:00");

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private HttpClient CookieClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    private static string? SetCookie(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.LastOrDefault(c => c.StartsWith(name + "=", StringComparison.Ordinal))
            : null;

    private Task<HttpResponseMessage> UpdateMeAsync(HttpClient client) =>
        client.PutAsJsonAsync("/api/v1/applicationuser/me", new { name = "Cookie" }, CT);

    [TestMethod]
    public async Task CookieLogin_SetsPersistentHttpOnlyLaxCookie_AndMeWorks()
    {
        var user = await CreateUserAsync(Roles.User);
        using var client = CookieClient();

        var login = await client.PostAsJsonAsync("/api/v1/identity/login?useCookies=true", new { userName = user.UserName, password = Password }, CT);

        login.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(login));
        var cookie = SetCookie(login, AuthCookie);
        cookie.Should().NotBeNull();
        cookie.Should().ContainEquivalentOf("httponly").And.ContainEquivalentOf("samesite=lax").And.ContainEquivalentOf("expires=");
        var expires = DateTimeOffset.Parse(cookie!.Split(';').Single(p => p.Trim().StartsWith("expires=", StringComparison.OrdinalIgnoreCase)).Split('=')[1]);
        expires.Should().BeCloseTo(DateTimeOffset.UtcNow.AddDays(30), TimeSpan.FromHours(1));

        var me = await client.GetAsync("/api/v1/applicationuser/me", CT);
        me.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadJsonAsync<JsonElement>(me)).GetProperty("id").GetString().Should().Be(user.Id);
    }

    [TestMethod]
    public async Task SessionCookieLogin_SetsCookieWithoutExpiry()
    {
        var user = await CreateUserAsync(Roles.User);
        using var client = CookieClient();

        var login = await client.PostAsJsonAsync("/api/v1/identity/login?useSessionCookies=true", new { userName = user.UserName, password = Password }, CT);

        login.StatusCode.Should().Be(HttpStatusCode.OK);
        SetCookie(login, AuthCookie).Should().NotBeNull().And.NotContainEquivalentOf("expires=");
        (await client.GetAsync("/api/v1/applicationuser/me", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task XsrfTokenCookie_IsReadableByScripts_ButAuthCookieIsNot()
    {
        // Angular copies XSRF-TOKEN into the X-XSRF-TOKEN header, so the cookie policy must not force it HttpOnly.
        var user = await CreateUserAsync(Roles.User);
        using var client = CookieClient();
        var login = await client.PostAsJsonAsync("/api/v1/identity/login?useCookies=true", new { userName = user.UserName, password = Password }, CT);

        var me = await client.GetAsync("/api/v1/applicationuser/me", CT);

        SetCookie(me, "XSRF-TOKEN").Should().NotBeNull().And.NotContainEquivalentOf("httponly");
        SetCookie(login, AuthCookie).Should().ContainEquivalentOf("httponly");
    }

    [TestMethod]
    public async Task AnonymousMe_Returns401()
    {
        using var client = CookieClient();

        (await client.GetAsync("/api/v1/applicationuser/me", CT)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task CookieRequest_WithoutXsrfHeader_IsRejected()
    {
        var user = await CreateUserAsync(Roles.User);
        using var client = await CookieLoginAsync(user, sendXsrfHeader: false);

        var response = await UpdateMeAsync(client);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadJsonAsync<JsonElement>(response)).GetProperty("code").GetString().Should().Be("antiforgery_failed");
    }

    [TestMethod]
    public async Task CookieRequest_WithWrongXsrfHeader_IsRejected()
    {
        var user = await CreateUserAsync(Roles.User);
        using var client = await CookieLoginAsync(user, sendXsrfHeader: false);
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", "not-a-token");

        (await UpdateMeAsync(client)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task CookieRequest_WithXsrfTokenOfAnotherSession_IsRejected()
    {
        // A token issued before sign-in (anonymous) doesn't fit the signed-in user.
        var user = await CreateUserAsync(Roles.User);
        using var client = CookieClient();
        var anonymous = await client.GetAsync("/api/v1/applicationuser/me", CT);
        var anonymousToken = XsrfTokenFrom(anonymous)!;
        (await client.PostAsJsonAsync("/api/v1/identity/login?useCookies=true", new { userName = user.UserName, password = Password }, CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", anonymousToken);

        var rejected = await UpdateMeAsync(client);

        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // The rejection carries a fresh token for the user, so a client can retry once.
        var fresh = XsrfTokenFrom(rejected);
        fresh.Should().NotBeNullOrEmpty();
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", fresh);
        (await UpdateMeAsync(client)).IsSuccessStatusCode.Should().BeTrue();
    }

    [TestMethod]
    public async Task CookieRequest_WithXsrfHeader_Succeeds()
    {
        var user = await CreateUserAsync(Roles.User);
        using var client = await CookieLoginAsync(user);

        var response = await UpdateMeAsync(client);

        response.IsSuccessStatusCode.Should().BeTrue(await Describe(response));
    }

    [TestMethod]
    public async Task TokenLogin_WithACookieSession_NeedsNoXsrfHeader()
    {
        // Sign-in endpoints start a new session, so a leftover cookie doesn't make them need the header.
        var user = await CreateUserAsync(Roles.User);
        using var client = await CookieLoginAsync(user, sendXsrfHeader: false);

        var login = await client.PostAsJsonAsync("/api/v1/identity/login", new { userName = user.UserName, password = Password }, CT);

        login.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(login));
        (await ReadJsonAsync<JsonElement>(login)).GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
    }

    [TestMethod]
    public async Task CookieRefresh_WithoutXsrfHeader_IsRejected()
    {
        // /refresh?useCookies=true turns the cookie session into bearer tokens, so it must be protected.
        var user = await CreateUserAsync(Roles.User);
        using var client = await CookieLoginAsync(user, sendXsrfHeader: false);

        var refresh = await client.PostAsJsonAsync("/api/v1/identity/refresh?useCookies=true", new { }, CT);

        refresh.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task BearerRequest_WithoutXsrfHeader_Succeeds()
    {
        // The mobile app (and the SPA inside it) sends bearer tokens and no XSRF header.
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await UpdateMeAsync(client);

        response.IsSuccessStatusCode.Should().BeTrue(await Describe(response));
    }

    [TestMethod]
    public async Task Logout_ClearsCookie()
    {
        var user = await CreateUserAsync(Roles.User);
        using var client = await CookieLoginAsync(user);

        var logout = await client.PostAsync("/api/v1/identity/logout?useCookies=true", null, CT);

        logout.StatusCode.Should().Be(HttpStatusCode.OK);
        SetCookie(logout, AuthCookie).Should().NotBeNull().And.ContainEquivalentOf("expires=Thu, 01 Jan 1970");
        (await client.GetAsync("/api/v1/applicationuser/me", CT)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task CookieEndpoint_SwapsRefreshTokenForPersistentCookie()
    {
        var user = await CreateUserAsync(Roles.User);
        using var anonymous = AnonymousClient();
        var tokens = await ReadJsonAsync<JsonElement>(
            await anonymous.PostAsJsonAsync("/api/v1/identity/login", new { userName = user.UserName, password = Password }, CT));
        using var client = CookieClient();

        var response = await client.PostAsJsonAsync("/api/v1/identity/cookie",
            new { refreshToken = tokens.GetProperty("refreshToken").GetString() }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        SetCookie(response, AuthCookie).Should().NotBeNull().And.ContainEquivalentOf("expires=");
        var me = await client.GetAsync("/api/v1/applicationuser/me", CT);
        me.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadJsonAsync<JsonElement>(me)).GetProperty("id").GetString().Should().Be(user.Id);
    }

    [TestMethod]
    public async Task CookieEndpoint_WithSessionCookies_SetsSessionCookie()
    {
        var user = await CreateUserAsync(Roles.User);
        using var anonymous = AnonymousClient();
        var tokens = await ReadJsonAsync<JsonElement>(
            await anonymous.PostAsJsonAsync("/api/v1/identity/login", new { userName = user.UserName, password = Password }, CT));
        using var client = CookieClient();

        var response = await client.PostAsJsonAsync("/api/v1/identity/cookie?useSessionCookies=true",
            new { refreshToken = tokens.GetProperty("refreshToken").GetString() }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        SetCookie(response, AuthCookie).Should().NotBeNull().And.NotContainEquivalentOf("expires=");
    }

    [TestMethod]
    public async Task CookieEndpoint_RejectsInvalidOrRevokedRefreshToken()
    {
        using var client = CookieClient();
        (await client.PostAsJsonAsync("/api/v1/identity/cookie", new { refreshToken = "garbage" }, CT))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/v1/identity/cookie", new { }, CT))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // A refresh token from before "sign out everywhere" no longer works.
        var user = await CreateUserAsync(Roles.User);
        using var anonymous = AnonymousClient();
        var tokens = await ReadJsonAsync<JsonElement>(
            await anonymous.PostAsJsonAsync("/api/v1/identity/login", new { userName = user.UserName, password = Password }, CT));
        using var bearer = AnonymousClient();
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());
        (await bearer.PostAsync("/api/v1/applicationuser/me/sign-out-everywhere", null, CT)).IsSuccessStatusCode.Should().BeTrue();

        var revoked = await client.PostAsJsonAsync("/api/v1/identity/cookie",
            new { refreshToken = tokens.GetProperty("refreshToken").GetString() }, CT);

        revoked.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        SetCookie(revoked, AuthCookie).Should().BeNull();
    }

    [TestMethod]
    public async Task SignOutEverywhere_EndsCookieSession()
    {
        var user = await CreateUserAsync(Roles.User);
        using var cookieClient = await CookieLoginAsync(user);
        (await cookieClient.GetAsync("/api/v1/applicationuser/me", CT)).StatusCode.Should().Be(HttpStatusCode.OK);

        // From another device (bearer), so the cookie client still holds its cookie.
        using var other = await LoginAsync(user);
        (await other.PostAsync("/api/v1/applicationuser/me/sign-out-everywhere", null, CT)).IsSuccessStatusCode.Should().BeTrue();

        (await cookieClient.GetAsync("/api/v1/applicationuser/me", CT)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task PasswordChange_EndsOtherCookieSessions()
    {
        var user = await CreateUserAsync(Roles.User);
        using var stolen = await CookieLoginAsync(user);
        using var own = await CookieLoginAsync(user);

        var change = await own.PostAsJsonAsync("/api/v1/identity/manage/info",
            new { oldPassword = Password, newPassword = "N3w-P@ssw0rd!" }, CT);

        change.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(change));
        (await stolen.GetAsync("/api/v1/applicationuser/me", CT)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
