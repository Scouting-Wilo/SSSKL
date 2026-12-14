using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>"Sign out everywhere" and the list of devices that get push notifications.</summary>
[TestClass]
public class SessionsIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<(HttpClient Client, string RefreshToken)> SignInAsync(ApplicationUser user)
    {
        using var anonymous = AnonymousClient();
        var response = await anonymous.PostAsJsonAsync("/api/v1/identity/login", new { userName = user.UserName, password = Password }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var tokens = await ReadJsonAsync<JsonElement>(response);
        var client = AnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());
        return (client, tokens.GetProperty("refreshToken").GetString()!);
    }

    private async Task RegisterDevicesAsync(HttpClient client)
    {
        (await client.PostAsJsonAsync("/api/v1/notifications/devices", new { token = $"tok-{Guid.NewGuid():N}", platform = "ios" }, CT))
            .IsSuccessStatusCode.Should().BeTrue();
        (await client.PostAsJsonAsync("/api/v1/notifications/subscribe", new
        {
            endpoint = $"https://updates.push.services.mozilla.com/wpush/v2/{Guid.NewGuid():N}",
            p256dh = "BNcRdreALRFXTkOOUHK1EtK2wtaz5Ry4YfYCA_0QTpQtUbVlUls0VJXg7A8u-Ts1XbjhazAkj7I99e8QcYP7DkM",
            auth = "tBHItJI5svbpez7KI4CCXg"
        }, CT)).IsSuccessStatusCode.Should().BeTrue();
    }

    private async Task<JsonElement> GetDevicesAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/notifications/devices", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        return await ReadJsonAsync<JsonElement>(response);
    }

    [TestMethod]
    public async Task Devices_ListsTheAppAndBrowsersWithoutTheirTokens()
    {
        var user = await CreateUserAsync(Roles.User);
        var (client, _) = await SignInAsync(user);
        await RegisterDevicesAsync(client);

        var devices = await GetDevicesAsync(client);

        devices.GetArrayLength().Should().Be(2);
        devices.EnumerateArray().Select(d => (d.GetProperty("kind").GetString(), d.GetProperty("platform").GetString()))
            .Should().BeEquivalentTo([("App", "iOS"), ("Browser", "Firefox")]);
        devices.GetRawText().Should().NotContain("tok-").And.NotContain("mozilla");
    }

    [TestMethod]
    public async Task RemoveDevice_RemovesOnlyYourOwn()
    {
        var (client, _) = await SignInAsync(await CreateUserAsync(Roles.User));
        await RegisterDevicesAsync(client);
        var (other, _) = await SignInAsync(await CreateUserAsync(Roles.User));
        var id = (await GetDevicesAsync(client))[0].GetProperty("id").GetGuid();

        (await other.DeleteAsync($"/api/v1/notifications/devices/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.DeleteAsync($"/api/v1/notifications/devices/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await GetDevicesAsync(client)).GetArrayLength().Should().Be(1);
    }

    [TestMethod]
    public async Task SignOutEverywhere_RejectsOldRefreshTokensAndForgetsDevices()
    {
        var user = await CreateUserAsync(Roles.User);
        var (client, refreshToken) = await SignInAsync(user);
        var (_, otherDeviceRefreshToken) = await SignInAsync(user);
        await RegisterDevicesAsync(client);

        var response = await client.PostAsync("/api/v1/applicationuser/me/sign-out-everywhere", null, CT);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));

        using var anonymous = AnonymousClient();
        foreach (var token in new[] { refreshToken, otherDeviceRefreshToken })
        {
            var refresh = await anonymous.PostAsJsonAsync("/api/v1/identity/refresh", new { refreshToken = token }, CT);
            refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
        (await GetDevicesAsync(client)).GetArrayLength().Should().Be(0);
        Factory.Emails.LastFor(user.Email!, nameof(SecurityAlert.SignedOutEverywhere)).Should().NotBeNull();

        // Signing in again works as before.
        var (_, fresh) = await SignInAsync(user);
        (await anonymous.PostAsJsonAsync("/api/v1/identity/refresh", new { refreshToken = fresh }, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
