using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>The "Ontdek SSSKL" page: seen once, reset for everyone by an admin. Own factory: the reset is global.</summary>
[TestClass]
public class FeatureTourIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<bool> PendingAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/applicationuser/me", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        return (await ReadJsonAsync<JsonElement>(response)).GetProperty("featureTourPending").GetBoolean();
    }

    [TestMethod]
    public async Task FeatureTour_SeenOnce_ShowsAgainAfterAdminReset()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        (await PendingAsync(member)).Should().BeTrue();

        var seen = await member.PostAsync("/api/v1/applicationuser/me/feature-tour/seen", null, CT);
        seen.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(seen));
        (await PendingAsync(member)).Should().BeFalse();

        var reset = await admin.PutAsync($"/api/v1/globalsettings/{GlobalSettingsKeys.FeatureTourResetOn}",
            JsonContent.Create(new { value = DateTime.UtcNow.AddSeconds(1).ToString("O") }), CT);
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(reset));
        (await PendingAsync(member)).Should().BeTrue();
    }

    [TestMethod]
    public async Task FeatureTourSeen_RequiresSignIn()
    {
        (await AnonymousClient().PostAsync("/api/v1/applicationuser/me/feature-tour/seen", null, CT))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
