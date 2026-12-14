using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Registrations;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>Admin endpoints refuse admins without 2FA or a passkey (Security:RequireAdminSecondFactor).</summary>
[TestClass]
public class AdminSecondFactorIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) =>
        _factory = new SssklWebApplicationFactory().WithSetting("Security:RequireAdminSecondFactor", "true");

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<JsonElement> GetMeAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/applicationuser/me", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        return await ReadJsonAsync<JsonElement>(response);
    }

    [TestMethod]
    public async Task AdminWithoutSecondFactor_IsRefusedOnAdminEndpoints()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        var response = await client.GetAsync("/api/v1/topup", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var problem = await ReadJsonAsync<JsonElement>(response);
        problem.GetProperty("code").GetString().Should().Be(AdminSecondFactor.ProblemCode);
        (await GetMeAsync(client)).GetProperty("secondFactorRequired").GetBoolean().Should().BeTrue();
    }

    [TestMethod]
    public async Task AdminWhoTurnsOnTwoFactor_IsLetThrough()
    {
        var admin = await CreateUserAsync(Roles.Admin);
        var client = await LoginAsync(admin);
        (await client.GetAsync("/api/v1/topup", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await userManager.SetTwoFactorEnabledAsync((await userManager.FindByIdAsync(admin.Id))!, true);
        }

        var response = await client.GetAsync("/api/v1/topup", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        (await GetMeAsync(client)).GetProperty("secondFactorRequired").GetBoolean().Should().BeFalse();
    }

    [TestMethod]
    public async Task AdminWithoutSecondFactor_KeepsTheMemberEndpoints()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        (await client.GetAsync("/api/v1/order/personal", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/identity/manage/info", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task AdminWithoutSecondFactor_CanStillOrder()
    {
        var product = await SeedProductAsync(price: 1m, stock: 5);
        var (client, admin) = await CreateAuthenticatedClientAsync(Roles.Admin, saldo: 10m);

        var response = await client.PostAsJsonAsync("/api/v1/order",
            new { products = new[] { product.Id }, users = new[] { Guid.Parse(admin.Id) }, amount = 1, split = false }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
    }

    [TestMethod]
    public async Task NonAdmin_HasNoSecondFactorRequirement()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await GetMeAsync(client)).GetProperty("secondFactorRequired").GetBoolean().Should().BeFalse();
    }
}
