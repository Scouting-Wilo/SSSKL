using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>Features admins switch off (Globale instellingen → Functies). Own factory: the setting is global.</summary>
[TestClass]
public class FeatureSwitchIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestCleanup]
    public async Task SwitchEverythingBackOn() => await SeedGlobalSettingAsync(GlobalSettingsKeys.DisabledFeatures, "");

    private async Task<List<string>> DisabledAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/applicationuser/me", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        return (await ReadJsonAsync<JsonElement>(response)).GetProperty("disabledFeatures")
            .EnumerateArray().Select(e => e.GetString()!).ToList();
    }

    [TestMethod]
    public async Task SwitchedOffFeatures_AnswerFeatureDisabled_ForMembersAndAdmins()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        (await DisabledAsync(member)).Should().BeEmpty();
        (await member.GetAsync("/api/v1/quote", CT)).StatusCode.Should().Be(HttpStatusCode.OK);

        // An admin switches quotes and transfers off through the settings endpoint, as the settings page does.
        var put = await admin.PutAsync($"/api/v1/globalsettings/{GlobalSettingsKeys.DisabledFeatures}",
            JsonContent.Create(new { value = "saldoTransfers,quotes,productWishes,giftDraws" }), CT);
        put.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(put));

        (await DisabledAsync(member)).Should().Equal(AppFeatures.Quotes, AppFeatures.SaldoTransfers, AppFeatures.ProductWishes, AppFeatures.GiftDraws);
        foreach (var client in new[] { member, admin })
        {
            var quotes = await client.GetAsync("/api/v1/quote", CT);
            quotes.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await ReadJsonAsync<JsonElement>(quotes)).GetProperty("code").GetString().Should().Be("feature_disabled");
            (await client.GetAsync("/api/v1/saldotransfer", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await client.GetAsync("/api/v1/productwish", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await client.GetAsync("/api/v1/giftdraw", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Everything else keeps working.
        (await member.GetAsync("/api/v1/events?futureOnly=true", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await member.GetAsync("/api/v1/order/initialize", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task SwitchedOffFeature_StillAsksAnonymousVisitorsToSignInFirst()
    {
        await SeedGlobalSettingAsync(GlobalSettingsKeys.DisabledFeatures, AppFeatures.Achievements);

        (await AnonymousClient().GetAsync("/api/v1/achievement/personal", CT)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AnonymousClient().GetAsync($"/api/v1/globalsettings/{GlobalSettingsKeys.DisabledFeatures}", CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task EventsOff_TakesPollsAlong_AndTheJaaroverzichtOffKeepsThisYearsStats()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        await SeedGlobalSettingAsync(GlobalSettingsKeys.DisabledFeatures, "events,yearInReview");

        (await DisabledAsync(member)).Should().Equal(AppFeatures.Events, AppFeatures.EventPolls, AppFeatures.YearInReview);
        (await member.GetAsync("/api/v1/eventpolls", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AnonymousClient().GetAsync("/api/v1/events/public", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var status = await member.GetAsync("/api/v1/yearinreview", CT);
        status.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(status));
        (await ReadJsonAsync<JsonElement>(status)).GetProperty("available").GetBoolean().Should().BeFalse();
        var thisYear = await member.GetAsync($"/api/v1/yearinreview/me?year={DateTime.UtcNow.Year}", CT);
        thisYear.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(thisYear));
    }
}
