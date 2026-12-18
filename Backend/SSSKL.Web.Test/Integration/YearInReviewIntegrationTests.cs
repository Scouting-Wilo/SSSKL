using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class YearInReviewIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task ThisYear_AddsUpOrdersEventsAndTheBestQuote()
    {
        var (client, me) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 50m);
        var product = await SeedProductAsync(price: 1.5m, name: $"Bier {Guid.NewGuid():N}"[..12]);
        var order = await client.PostAsJsonAsync("/api/v1/order",
            new { products = new[] { product.Id }, users = new[] { Guid.Parse(me.Id) }, amount = 3, split = false }, CT);
        order.IsSuccessStatusCode.Should().BeTrue(await Describe(order));

        var now = DateTime.UtcNow;
        await WithDbAsync(async db =>
        {
            var e = new Event { Title = "Borrel", Description = "", CreatorId = me.Id, StartDateTime = now.AddMinutes(-30), EndDateTime = now.AddHours(2) };
            e.Responses.Add(new EventResponse { EventId = e.Id, UserId = me.Id, Status = EventResponseStatus.Accepted });
            db.Event.Add(e);
            var quote = new Quote { Text = "Nog eentje dan", DateSaid = now, CreatedById = me.Id };
            quote.Authors.Add(new QuoteAuthor { QuoteId = quote.Id, ApplicationUserId = me.Id });
            db.Quote.Add(quote);
            db.QuoteVote.Add(new QuoteVote { QuoteId = quote.Id, UserId = me.Id });
            await db.SaveChangesAsync(CT);
            return true;
        });

        var year = TimeZoneInfo.ConvertTimeFromUtc(now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam")).Year;
        var response = await client.GetAsync($"/api/v1/yearinreview/me?year={year}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var dto = await ReadJsonAsync<JsonElement>(response);
        dto.GetProperty("totalItems").GetInt32().Should().Be(3);
        dto.GetProperty("totalSpent").GetDecimal().Should().Be(4.5m);
        dto.GetProperty("topProducts")[0].GetProperty("name").GetString().Should().Be(product.Name);
        dto.GetProperty("eventsAttended").GetInt32().Should().Be(1);
        dto.GetProperty("bestQuote").GetProperty("votes").GetInt32().Should().Be(1);
        dto.GetProperty("rank").GetInt32().Should().BeGreaterThan(0);
        dto.GetProperty("activeDays").GetInt32().Should().Be(1);
    }

    [TestMethod]
    public async Task Review_FollowsTheLiveDay_AdminsPreview()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var future = DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd");
        await SeedGlobalSettingAsync(GlobalSettingsKeys.YearInReviewLiveOn, future);

        var status = await ReadJsonAsync<JsonElement>(await member.GetAsync("/api/v1/yearinreview", CT));
        status.GetProperty("available").GetBoolean().Should().BeFalse();
        (await member.GetAsync("/api/v1/yearinreview/me", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var preview = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/yearinreview", CT));
        preview.GetProperty("available").GetBoolean().Should().BeTrue();
        preview.GetProperty("isPreview").GetBoolean().Should().BeTrue();
        (await admin.GetAsync("/api/v1/yearinreview/me", CT)).StatusCode.Should().Be(HttpStatusCode.OK);

        await SeedGlobalSettingAsync(GlobalSettingsKeys.YearInReviewLiveOn, DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd"));
        var open = await ReadJsonAsync<JsonElement>(await member.GetAsync("/api/v1/yearinreview", CT));
        open.GetProperty("available").GetBoolean().Should().BeTrue();
        open.GetProperty("isPreview").GetBoolean().Should().BeFalse();
        (await member.GetAsync("/api/v1/yearinreview/me", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
