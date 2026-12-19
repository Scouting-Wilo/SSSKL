using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class TodayIntegrationTests : IntegrationTestBase
{
    private const string Url = "/api/v1/today";

    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task Get_ShowsTheRunningEventWithMyRsvp_AndPollsUntilIAnswer()
    {
        var (client, me) = await CreateAuthenticatedClientAsync(Roles.User);
        var title = $"Borrel {Guid.NewGuid():N}"[..20];
        var now = DateTime.UtcNow;
        var eventId = await WithDbAsync(async db =>
        {
            var e = new Event { Title = title, Description = "", CreatorId = me.Id, StartDateTime = now.AddHours(-1), EndDateTime = now.AddMinutes(30) };
            e.Responses.Add(new EventResponse { EventId = e.Id, UserId = me.Id, Status = EventResponseStatus.Accepted });
            db.Event.Add(e);
            await db.SaveChangesAsync(CT);
            return e.Id;
        });

        var pollTitle = $"Peiling {Guid.NewGuid():N}"[..20];
        var created = await client.PostAsJsonAsync("/api/v1/eventpolls", new
        {
            title = pollTitle,
            deadline = now.AddDays(3),
            options = new[] { new { startDateTime = now.AddDays(7) }, new { startDateTime = now.AddDays(8) } }
        }, CT);
        created.IsSuccessStatusCode.Should().BeTrue(await Describe(created));
        var poll = await ReadJsonAsync<JsonElement>(created);

        var response = await client.GetAsync(Url, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var today = await ReadJsonAsync<JsonElement>(response);
        today.GetProperty("date").GetString().Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}$");
        var ev = today.GetProperty("events").EnumerateArray().Single(e => e.GetProperty("id").GetGuid() == eventId);
        ev.GetProperty("userResponse").GetString().Should().Be(nameof(EventResponseStatus.Accepted));
        today.GetProperty("openPolls").EnumerateArray().Select(p => p.GetProperty("title").GetString()).Should().Contain(pollTitle);

        var optionId = poll.GetProperty("options")[0].GetProperty("id").GetGuid();
        var answer = await client.PutAsJsonAsync($"/api/v1/eventpolls/{poll.GetProperty("id").GetGuid()}/options/{optionId}/answer",
            new { answer = nameof(EventPollAnswer.Yes) }, CT);
        answer.IsSuccessStatusCode.Should().BeTrue(await Describe(answer));

        var after = await ReadJsonAsync<JsonElement>(await client.GetAsync(Url, CT));
        after.GetProperty("openPolls").EnumerateArray().Select(p => p.GetProperty("title").GetString()).Should().NotContain(pollTitle);
    }

    [TestMethod]
    public async Task Get_HidesEventsForOtherRoles_AndEventsThatEnded()
    {
        var (client, me) = await CreateAuthenticatedClientAsync(Roles.User);
        var restricted = $"Bestuur {Guid.NewGuid():N}"[..20];
        var ended = $"Klaar {Guid.NewGuid():N}"[..20];
        var now = DateTime.UtcNow;
        await WithDbAsync(async db =>
        {
            var role = db.Roles.Single(r => r.Name == Roles.Admin);
            db.Event.Add(new Event { Title = restricted, Description = "", CreatorId = me.Id, StartDateTime = now.AddMinutes(-10), EndDateTime = now.AddMinutes(20), RequiredRoles = [role] });
            db.Event.Add(new Event { Title = ended, Description = "", CreatorId = me.Id, StartDateTime = now.AddHours(-3), EndDateTime = now.AddMinutes(-1) });
            await db.SaveChangesAsync(CT);
            return true;
        });

        var today = await ReadJsonAsync<JsonElement>(await client.GetAsync(Url, CT));

        var titles = today.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("title").GetString()).ToList();
        titles.Should().NotContain(restricted).And.NotContain(ended);
    }
}
