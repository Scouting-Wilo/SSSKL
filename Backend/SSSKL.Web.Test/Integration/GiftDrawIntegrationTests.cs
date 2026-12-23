using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class GiftDrawIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<Guid> CreateAsync(HttpClient client, object? body = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/giftdraw",
            body ?? new { name = "Sinterklaas", budget = 15m, exchangeOn = "2026-12-05" }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        return (await ReadJsonAsync<JsonElement>(response)).GetProperty("id").GetGuid();
    }

    private async Task<JsonElement> GetAsync(HttpClient client, Guid id) =>
        await client.GetFromJsonAsync<JsonElement>($"/api/v1/giftdraw/{id}", CT);

    [TestMethod]
    public async Task Draw_GivesEveryoneOneOtherParticipant_AndShowsOnlyTheirOwnLot()
    {
        var (organiser, organiserUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var members = new List<(HttpClient Client, string Id)> { (organiser, organiserUser.Id) };
        var id = await CreateAsync(organiser);
        for (var i = 0; i < 3; i++)
        {
            var (client, user) = await CreateAuthenticatedClientAsync(Roles.User);
            var joined = await client.PostAsync($"/api/v1/giftdraw/{id}/join", null, CT);
            joined.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(joined));
            members.Add((client, user.Id));
        }
        var wish = await members[1].Client.PutAsJsonAsync($"/api/v1/giftdraw/{id}/wishlist", new { wishlist = "  Sokken  " }, CT);
        (await ReadJsonAsync<JsonElement>(wish)).GetProperty("myWishlist").GetString().Should().Be("Sokken");

        // Members can't draw; the organiser can.
        (await members[1].Client.PostAsync($"/api/v1/giftdraw/{id}/draw", null, CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var drawn = await organiser.PostAsync($"/api/v1/giftdraw/{id}/draw", null, CT);
        drawn.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(drawn));

        var recipients = new List<string>();
        foreach (var (client, userId) in members)
        {
            var draw = await GetAsync(client, id);
            draw.GetProperty("isDrawn").GetBoolean().Should().BeTrue();
            draw.GetProperty("participantCount").GetInt32().Should().Be(4);
            var recipient = draw.GetProperty("recipient");
            var recipientId = recipient.GetProperty("id").GetString()!;
            recipientId.Should().NotBe(userId);
            recipients.Add(recipientId);
            recipient.GetProperty("wishlist").GetString().Should().Be(recipientId == members[1].Id ? "Sokken" : null);
            // Nobody else's lot or wish list leaks through the participant list.
            foreach (var participant in draw.GetProperty("participants").EnumerateArray())
            {
                participant.GetProperty("wishlist").ValueKind.Should().Be(JsonValueKind.Null);
            }
        }
        recipients.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(members.Select(m => m.Id));

        // Everyone hears about it.
        var notified = await WithDbAsync(db => db.Notification.CountAsync(n => n.LinkUri == $"/lootjes/{id}", CT));
        notified.Should().Be(4);

        // After the draw nobody can join or leave until it is undone.
        var (late, _) = await CreateAuthenticatedClientAsync(Roles.User);
        (await late.PostAsync($"/api/v1/giftdraw/{id}/join", null, CT)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await members[2].Client.DeleteAsync($"/api/v1/giftdraw/{id}/join", CT)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var reset = await organiser.DeleteAsync($"/api/v1/giftdraw/{id}/draw", CT);
        var afterReset = await ReadJsonAsync<JsonElement>(reset);
        afterReset.GetProperty("isDrawn").GetBoolean().Should().BeFalse();
        afterReset.GetProperty("recipient").ValueKind.Should().Be(JsonValueKind.Null);
        (await late.PostAsync($"/api/v1/giftdraw/{id}/join", null, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Draw_NeedsThreeParticipants()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateAsync(organiser);
        await other.PostAsync($"/api/v1/giftdraw/{id}/join", null, CT);

        var response = await organiser.PostAsync($"/api/v1/giftdraw/{id}/draw", null, CT);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [TestMethod]
    public async Task Organiser_AddsAndRemovesMembers_OthersCannot()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, otherUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var kiosk = await CreateUserAsync(Roles.Kiosk);
        var id = await CreateAsync(organiser, new { name = "Kerst", join = false });
        (await GetAsync(organiser, id)).GetProperty("isParticipant").GetBoolean().Should().BeFalse();

        var added = await organiser.PostAsJsonAsync($"/api/v1/giftdraw/{id}/participants", new { userId = otherUser.Id }, CT);
        added.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(added));
        (await GetAsync(other, id)).GetProperty("isParticipant").GetBoolean().Should().BeTrue();

        // Kiosk accounts can't take part; other members can't add or remove anyone.
        (await organiser.PostAsJsonAsync($"/api/v1/giftdraw/{id}/participants", new { userId = kiosk.Id }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await other.PostAsJsonAsync($"/api/v1/giftdraw/{id}/participants", new { userId = kiosk.Id }, CT))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var removed = await organiser.DeleteAsync($"/api/v1/giftdraw/{id}/participants/{otherUser.Id}", CT);
        (await ReadJsonAsync<JsonElement>(removed)).GetProperty("participantCount").GetInt32().Should().Be(0);
    }

    [TestMethod]
    public async Task Create_RejectsInvalidInput_AndOnlyTheOrganiserOrAnAdminDeletes()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        (await organiser.PostAsJsonAsync("/api/v1/giftdraw", new { name = " " }, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await organiser.PostAsJsonAsync("/api/v1/giftdraw", new { name = "Duur", budget = 5000m }, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var id = await CreateAsync(organiser);
        var draw = await GetAsync(other, id);
        draw.GetProperty("canManage").GetBoolean().Should().BeFalse();
        draw.GetProperty("budget").GetDecimal().Should().Be(15m);
        draw.GetProperty("exchangeOn").GetString().Should().Be("2026-12-05");

        (await other.DeleteAsync($"/api/v1/giftdraw/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.DeleteAsync($"/api/v1/giftdraw/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await other.GetAsync($"/api/v1/giftdraw/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
