using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class EventIntegrationTests : IntegrationTestBase
{
    // Smallest valid PNG (1x1 transparent pixel).
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static MultipartFormDataContent EventForm(string title = "Opkomst", string description = "<p>Gezellig</p>", IEnumerable<string>? requiredRoles = null, IList<string>? organiserIds = null)
    {
        var start = DateTime.UtcNow.Date.AddDays(7).AddHours(19);
        var form = new MultipartFormDataContent
        {
            { new StringContent(title), "Title" },
            { new StringContent(description), "Description" },
            { new StringContent(start.ToString("yyyy-MM-ddTHH:mm:ssZ")), "StartDateTime" },
            { new StringContent(start.AddHours(2).ToString("yyyy-MM-ddTHH:mm:ssZ")), "EndDateTime" },
        };
        foreach (var role in requiredRoles ?? [])
        {
            form.Add(new StringContent(role), "RequiredRoles");
        }
        // Indexed, like the SPA sends them.
        for (var i = 0; i < (organiserIds?.Count ?? 0); i++)
        {
            form.Add(new StringContent(organiserIds![i]), $"OrganiserIds[{i}]");
        }
        return form;
    }

    private static ByteArrayContent File(byte[] bytes, string contentType)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return content;
    }

    private async Task<Guid> CreateEventAsync(HttpClient client, MultipartFormDataContent? form = null)
    {
        var response = await client.PostAsync("/api/v1/events", form ?? EventForm(), CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        return (await ReadJsonAsync<JsonElement>(response)).GetProperty("id").GetGuid();
    }

    private Task<Event> LoadEventAsync(Guid id) =>
        WithDbAsync(db => db.Event.AsNoTracking().SingleAsync(e => e.Id == id, CT));

    [TestMethod]
    public async Task Create_Weekly_MakesSeparateEventsUntilTheDate()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var title = $"Wekelijks {Guid.NewGuid():N}";
        var form = EventForm(title);
        var until = DateTime.UtcNow.Date.AddDays(7 + 21);
        form.Add(new StringContent("weekly"), "Repeat");
        form.Add(new StringContent(until.ToString("yyyy-MM-dd")), "RepeatUntil");

        var response = await organiser.PostAsync("/api/v1/events", form, CT);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        (await ReadJsonAsync<JsonElement>(response)).GetProperty("createdCount").GetInt32().Should().Be(4);
        var starts = await WithDbAsync(db => db.Event.AsNoTracking().Where(e => e.Title == title)
            .OrderBy(e => e.StartDateTime).Select(e => e.StartDateTime).ToListAsync(CT));
        starts.Should().HaveCount(4);
        starts.Zip(starts.Skip(1), (a, b) => (b - a).TotalDays).Should().AllSatisfy(d => d.Should().BeInRange(6.9, 7.1));
    }

    [TestMethod]
    public async Task Create_UnknownRepeat_Returns400()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var form = EventForm();
        form.Add(new StringContent("daily"), "Repeat");
        form.Add(new StringContent(DateTime.UtcNow.Date.AddDays(30).ToString("yyyy-MM-dd")), "RepeatUntil");

        var response = await organiser.PostAsync("/api/v1/events", form, CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Rsvp_WhenFull_Returns409_ButDecliningStillWorks()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var form = EventForm();
        form.Add(new StringContent("1"), "MaxAttendees");
        var id = await CreateEventAsync(organiser, form);
        var (first, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (second, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await first.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", new { status = "Accepted" }, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await second.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", new { status = "Accepted" }, CT)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await second.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", new { status = "Declined" }, CT)).StatusCode.Should().Be(HttpStatusCode.OK);

        var dto = await ReadJsonAsync<JsonElement>(await second.GetAsync($"/api/v1/events/{id}", CT));
        dto.GetProperty("maxAttendees").GetInt32().Should().Be(1);
        dto.GetProperty("isFull").GetBoolean().Should().BeTrue();
        dto.GetProperty("responsesClosed").GetBoolean().Should().BeFalse();
    }

    [TestMethod]
    public async Task Rsvp_AfterDeadline_Returns409()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var form = EventForm();
        form.Add(new StringContent(DateTime.UtcNow.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm:ssZ")), "ResponseDeadline");
        var id = await CreateEventAsync(organiser, form);

        var response = await organiser.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", new { status = "Accepted" }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LoadEventAsync(id)).ResponseDeadline!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [TestMethod]
    public async Task Calendar_DownloadAndPersonalFeed()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(client, EventForm(title: "Feestavond"));

        var ics = await client.GetAsync($"/api/v1/events/{id}/calendar", CT);
        ics.StatusCode.Should().Be(HttpStatusCode.OK);
        ics.Content.Headers.ContentType!.MediaType.Should().Be("text/calendar");
        (await ics.Content.ReadAsStringAsync(CT)).Should().Contain("SUMMARY:Feestavond");

        var feed = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/events/calendar/feed", CT));
        var path = feed.GetProperty("path").GetString()!;
        path.Should().StartWith("/api/v1/events/calendar/").And.EndWith(".ics");
        (await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/events/calendar/feed", CT))).GetProperty("path").GetString().Should().Be(path);

        using var anonymous = AnonymousClient();
        var body = await anonymous.GetStringAsync(path, CT);
        body.Should().Contain("SUMMARY:Feestavond").And.Contain("X-WR-CALNAME");

        var reset = await ReadJsonAsync<JsonElement>(await client.PostAsync("/api/v1/events/calendar/feed/reset", null, CT));
        reset.GetProperty("path").GetString().Should().NotBe(path);
        (await anonymous.GetAsync(path, CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Create_WithoutImage_Returns201_AndSanitizesDescription()
    {
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User);

        var id = await CreateEventAsync(client, EventForm(description: "<p>Hoi</p><script>alert(1)</script>"));

        var stored = await LoadEventAsync(id);
        stored.CreatorId.Should().Be(user.Id);
        stored.Description.Should().Contain("Hoi").And.NotContain("script");
    }

    [TestMethod]
    public async Task Create_WithPngImage_StoresBlobAndExposesImageUrl()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var blobsBefore = Factory.Blobs.Blobs.Count;
        var form = EventForm();
        form.Add(File(Png, "image/png"), "image", "pixel.png");

        var id = await CreateEventAsync(client, form);

        Factory.Blobs.Blobs.Count.Should().Be(blobsBefore + 1);
        var dto = await ReadJsonAsync<JsonElement>(await client.GetAsync($"/api/v1/events/{id}", CT));
        dto.GetProperty("imageUrl").GetString().Should().NotBeNullOrEmpty();
    }

    [TestMethod]
    public async Task Create_UnsupportedImage_Returns400()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var form = EventForm();
        form.Add(File("not an image"u8.ToArray(), "text/plain"), "image", "notes.txt");

        var response = await client.PostAsync("/api/v1/events", form, CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Create_AsKiosk_Returns403()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.Kiosk);

        (await client.PostAsync("/api/v1/events", EventForm(), CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Update_ViaPostMultipart_UpdatesEvent()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(client);

        var response = await client.PostAsync($"/api/v1/events/{id}", EventForm("Nieuwe titel", "Nieuwe omschrijving"), CT);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));
        var stored = await LoadEventAsync(id);
        stored.Title.Should().Be("Nieuwe titel");
        stored.Description.Should().Be("Nieuwe omschrijving");
    }

    [TestMethod]
    public async Task Update_WithEmptyForm_Returns400_AndKeepsEvent()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(client, EventForm("Blijft staan"));

        using var emptyForm = new MultipartFormDataContent();
        var response = await client.PostAsync($"/api/v1/events/{id}", emptyForm, CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await LoadEventAsync(id)).Title.Should().Be("Blijft staan");
    }

    [TestMethod]
    public async Task Update_ByNonCreator_Returns403()
    {
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(creator);

        (await other.PutAsync($"/api/v1/events/{id}", EventForm("Gekaapt"), CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Delete_ByCreator_Returns204_UnknownReturns404()
    {
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(creator);

        (await other.DeleteAsync($"/api/v1/events/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await creator.DeleteAsync($"/api/v1/events/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await creator.DeleteAsync($"/api/v1/events/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Rsvp_Accept_ListsUserAsAccepted()
    {
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (guest, guestUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(creator);

        var response = await guest.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", new { status = (int)EventResponseStatus.Accepted }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var dto = await ReadJsonAsync<JsonElement>(await guest.GetAsync($"/api/v1/events/{id}", CT));
        dto.GetProperty("acceptedUsers").EnumerateArray().Select(u => u.GetProperty("userId").GetString()).Should().Contain(guestUser.Id);
    }

    [TestMethod]
    public async Task Rsvp_WithoutRequiredRole_Returns403()
    {
        var role = await CreateRoleAsync();
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (outsider, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (member, memberUser) = await CreateAuthenticatedClientAsync(Roles.User);
        await AddToRoleAsync(memberUser, role);
        var id = await CreateEventAsync(creator, EventForm(requiredRoles: [role]));
        var accept = new { status = (int)EventResponseStatus.Accepted };

        (await outsider.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", accept, CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.PostAsJsonAsync($"/api/v1/events/{id}/rsvp", accept, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task Public_IsAnonymous_ListIsNot()
    {
        (await AnonymousClient().GetAsync("/api/v1/events/public", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await AnonymousClient().GetAsync("/api/v1/events", CT)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static List<string?> OrganiserIdsOf(JsonElement dto) =>
        dto.GetProperty("organisers").EnumerateArray().Select(u => u.GetProperty("userId").GetString()).ToList();

    [TestMethod]
    public async Task Organisers_CoOrganiserCanEditButNotDelete_AndOldClientsKeepThem()
    {
        var (creator, creatorUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var (co, coUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(creator, EventForm(organiserIds: [creatorUser.Id, coUser.Id]));

        var dto = await ReadJsonAsync<JsonElement>(await creator.GetAsync($"/api/v1/events/{id}", CT));
        OrganiserIdsOf(dto).Should().Equal(creatorUser.Id, coUser.Id);
        dto.GetProperty("creatorId").GetString().Should().Be(creatorUser.Id);

        // A co-organiser may edit; a form without OrganiserIds (older clients) keeps the organisers.
        var update = await co.PutAsync($"/api/v1/events/{id}", EventForm("Door co"), CT);
        update.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(update));
        dto = await ReadJsonAsync<JsonElement>(await creator.GetAsync($"/api/v1/events/{id}", CT));
        dto.GetProperty("title").GetString().Should().Be("Door co");
        OrganiserIdsOf(dto).Should().Equal(creatorUser.Id, coUser.Id);

        (await other.PutAsync($"/api/v1/events/{id}", EventForm("Gekaapt"), CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await co.DeleteAsync($"/api/v1/events/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Sending only the creator removes the co-organiser, who then can't edit any more.
        (await creator.PutAsync($"/api/v1/events/{id}", EventForm(organiserIds: [creatorUser.Id]), CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        OrganiserIdsOf(await ReadJsonAsync<JsonElement>(await creator.GetAsync($"/api/v1/events/{id}", CT))).Should().Equal(creatorUser.Id);
        (await co.PutAsync($"/api/v1/events/{id}", EventForm("Weer"), CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Create_WithUnknownOrganiser_Returns400()
    {
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await creator.PostAsync("/api/v1/events", EventForm(organiserIds: ["no-such-user"]), CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, await Describe(response));
    }

    [TestMethod]
    public async Task ShareLink_ForWhatsApp_ReturnsOpenGraphPage()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser, EventForm(title: "Kampvuur & marshmallows", description: "<p>Neem een stok mee</p>"));
        var crawler = AnonymousClient();
        crawler.DefaultRequestHeaders.UserAgent.ParseAdd("WhatsApp/2.24.25.79 A");

        var response = await crawler.GetAsync($"/share/events/{id}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        response.Headers.Vary.Should().Contain("User-Agent");
        response.Headers.CacheControl!.Private.Should().BeTrue();
        var html = await response.Content.ReadAsStringAsync(CT);
        html.Should().Contain("<meta property=\"og:title\" content=\"Kampvuur &amp; marshmallows\">")
            .And.Contain($"<meta property=\"og:url\" content=\"https://localhost/share/events/{id}\">")
            .And.Contain("<meta property=\"og:image\" content=\"https://localhost/og/ssskl.jpg\">")
            .And.Contain("Neem een stok mee");
    }

    [TestMethod]
    public async Task ShareLink_ForPeople_RedirectsToTheEvent()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var browser = AnonymousClient();
        browser.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1");

        var response = await browser.GetAsync($"/share/events/{id}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location.Should().Be(new Uri($"https://localhost/events/{id}"));
    }

    [TestMethod]
    public async Task ShareLink_ForUnknownEvent_RedirectsCrawlersToTheSite()
    {
        var id = Guid.NewGuid();
        var crawler = AnonymousClient();
        crawler.DefaultRequestHeaders.UserAgent.ParseAdd("facebookexternalhit/1.1");

        var response = await crawler.GetAsync($"/share/events/{id}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location.Should().Be(new Uri($"https://localhost/events/{id}"));
    }

    [TestMethod]
    public async Task ShareLink_FirstVersionUnderApi_StillWorks()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var crawler = AnonymousClient();
        crawler.DefaultRequestHeaders.UserAgent.ParseAdd("WhatsApp/2.24.25.79 A");

        var response = await crawler.GetAsync($"/api/share/events/{id}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        (await response.Content.ReadAsStringAsync(CT)).Should().Contain($"https://localhost/share/events/{id}");
    }
}
