using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class EventAnswerAndBringListIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<Guid> CreateEventAsync(HttpClient client)
    {
        var start = DateTime.UtcNow.Date.AddDays(7).AddHours(19);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Kampvuur"), "Title" },
            { new StringContent("<p>Gezellig</p>"), "Description" },
            { new StringContent(start.ToString("yyyy-MM-ddTHH:mm:ssZ")), "StartDateTime" },
            { new StringContent(start.AddHours(2).ToString("yyyy-MM-ddTHH:mm:ssZ")), "EndDateTime" },
        };
        var response = await client.PostAsync("/api/v1/events", form, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        return (await ReadJsonAsync<JsonElement>(response)).GetProperty("id").GetGuid();
    }

    [TestMethod]
    public async Task Answer_Maybe_WithANote_ShowsAsMaybeButNotInTheV1Fields()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var (member, memberId) = await CreateAuthenticatedClientAsync(Roles.User);

        var answered = await member.PutAsJsonAsync($"/api/v1/events/{id}/answer", new { answer = "maybe", note = "  Kom wat later  " }, CT);

        answered.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(answered));
        var dto = await ReadJsonAsync<JsonElement>(answered);
        dto.GetProperty("userAnswer").GetString().Should().Be("maybe");
        dto.GetProperty("userNote").GetString().Should().Be("Kom wat later");
        dto.GetProperty("userResponse").ValueKind.Should().Be(JsonValueKind.Null);
        dto.GetProperty("acceptedUsers").GetArrayLength().Should().Be(0);
        dto.GetProperty("declinedUsers").GetArrayLength().Should().Be(0);
        var maybe = dto.GetProperty("maybeUsers")[0];
        maybe.GetProperty("userId").GetString().Should().Be(memberId.Id);
        maybe.GetProperty("note").GetString().Should().Be("Kom wat later");

        // The organiser sees the note too; the old rsvp keeps it while changing the answer.
        (await member.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", new { status = "Accepted" }, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        var seen = await ReadJsonAsync<JsonElement>(await organiser.GetAsync($"/api/v1/events/{id}", CT));
        seen.GetProperty("acceptedUsers")[0].GetProperty("note").GetString().Should().Be("Kom wat later");
        seen.GetProperty("maybeUsers").GetArrayLength().Should().Be(0);
    }

    [TestMethod]
    public async Task SignedOut_SeesNoResponsesOrNotes()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        (await member.PutAsJsonAsync($"/api/v1/events/{id}/answer", new { answer = "no", note = "Ben ziek" }, CT)).EnsureSuccessStatusCode();
        var anonymous = AnonymousClient();

        var byId = await anonymous.GetStringAsync($"/api/v1/events/{id}", CT);
        var list = await anonymous.GetStringAsync("/api/v1/events/public?futureOnly=true&take=100", CT);

        byId.Should().NotContain("Ben ziek");
        list.Should().NotContain("Ben ziek");
        var dto = JsonSerializer.Deserialize<JsonElement>(byId);
        dto.GetProperty("declinedUsers").GetArrayLength().Should().Be(0);
        dto.GetProperty("acceptedUsers").GetArrayLength().Should().Be(0);
        dto.GetProperty("maybeUsers").GetArrayLength().Should().Be(0);

        // Members still see who answered, with the note.
        var seen = await ReadJsonAsync<JsonElement>(await organiser.GetAsync($"/api/v1/events/{id}", CT));
        seen.GetProperty("declinedUsers")[0].GetProperty("note").GetString().Should().Be("Ben ziek");
    }

    [TestMethod]
    public async Task Rsvp_V1_RefusesMaybe_AndAnswerRefusesUnknownOrLongNotes()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await member.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", new { status = "Maybe" }, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await member.PutAsJsonAsync($"/api/v1/events/{id}/answer", new { answer = "wellicht" }, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await member.PutAsJsonAsync($"/api/v1/events/{id}/answer", new { answer = "yes", note = new string('x', 141) }, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task BringList_OrganisersAddMembersClaimOneAtATime()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var (anna, annaId) = await CreateAuthenticatedClientAsync(Roles.User);
        var (bert, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await anna.PostAsJsonAsync($"/api/v1/events/{id}/bringlist", new { name = "Chips" }, CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var added = await organiser.PostAsJsonAsync($"/api/v1/events/{id}/bringlist", new { name = " Marshmallows " }, CT);
        added.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(added));
        var itemId = (await ReadJsonAsync<JsonElement>(added)).GetProperty("id").GetGuid();
        (await organiser.PostAsJsonAsync($"/api/v1/events/{id}/bringlist", new { name = "Stokken" }, CT)).StatusCode.Should().Be(HttpStatusCode.OK);

        var claimed = await anna.PostAsync($"/api/v1/events/{id}/bringlist/{itemId}/claim", null, CT);
        claimed.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(claimed));
        (await ReadJsonAsync<JsonElement>(claimed)).GetProperty("claimedBy").GetProperty("userId").GetString().Should().Be(annaId.Id);
        (await bert.PostAsync($"/api/v1/events/{id}/bringlist/{itemId}/claim", null, CT)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await bert.DeleteAsync($"/api/v1/events/{id}/bringlist/{itemId}/claim", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var list = await ReadJsonAsync<JsonElement>(await bert.GetAsync($"/api/v1/events/{id}/bringlist", CT));
        list.GetProperty("canManage").GetBoolean().Should().BeFalse();
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).Should().Equal("Marshmallows", "Stokken");

        var freed = await anna.DeleteAsync($"/api/v1/events/{id}/bringlist/{itemId}/claim", CT);
        (await ReadJsonAsync<JsonElement>(freed)).GetProperty("claimedBy").ValueKind.Should().Be(JsonValueKind.Null);
        (await bert.PostAsync($"/api/v1/events/{id}/bringlist/{itemId}/claim", null, CT)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await organiser.DeleteAsync($"/api/v1/events/{id}/bringlist/{itemId}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var after = await ReadJsonAsync<JsonElement>(await organiser.GetAsync($"/api/v1/events/{id}/bringlist", CT));
        after.GetProperty("canManage").GetBoolean().Should().BeTrue();
        after.GetProperty("items").GetArrayLength().Should().Be(1);
    }

    [TestMethod]
    public async Task BringList_AnotherEventsItem_Is404()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var first = await CreateEventAsync(organiser);
        var second = await CreateEventAsync(organiser);
        var added = await organiser.PostAsJsonAsync($"/api/v1/events/{first}/bringlist", new { name = "Bier" }, CT);
        var itemId = (await ReadJsonAsync<JsonElement>(added)).GetProperty("id").GetGuid();

        (await organiser.DeleteAsync($"/api/v1/events/{second}/bringlist/{itemId}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
