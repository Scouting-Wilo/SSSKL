using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class EventPollIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static object PollBody(string title, params string[] roles)
    {
        var start = DateTime.UtcNow.Date.AddDays(14).AddHours(18);
        return new
        {
            title,
            description = "Wanneer kan iedereen?",
            deadline = DateTime.UtcNow.AddDays(3),
            requiredRoles = roles,
            options = new object[]
            {
                new { startDateTime = start },
                new { startDateTime = start.AddDays(1), endDateTime = start.AddDays(1).AddHours(3) }
            }
        };
    }

    private async Task<JsonElement> CreatePollAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/v1/eventpolls", body, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        return await ReadJsonAsync<JsonElement>(response);
    }

    [TestMethod]
    public async Task Flow_CreateAnswerCloseAndPlanTheEvent()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (member, memberUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var title = $"Peiling {Guid.NewGuid():N}";

        var poll = await CreatePollAsync(organiser, PollBody(title));
        var pollId = poll.GetProperty("id").GetGuid();
        var options = poll.GetProperty("options").EnumerateArray().Select(o => o.GetProperty("id").GetGuid()).ToList();
        options.Should().HaveCount(2);

        // Everyone who may answer got an in-app notification linking to the poll.
        var notified = await WithDbAsync(db => db.Notification.AnyAsync(n => n.UserId == memberUser.Id && n.LinkUri == $"/events/polls/{pollId}", CT));
        notified.Should().BeTrue();

        // Answer, then change the answer.
        (await member.PutAsJsonAsync($"/api/v1/eventpolls/{pollId}/options/{options[0]}/answer", new { answer = "Maybe" }, CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var answered = await member.PutAsJsonAsync($"/api/v1/eventpolls/{pollId}/options/{options[0]}/answer", new { answer = "Yes" }, CT);
        answered.StatusCode.Should().Be(HttpStatusCode.OK);
        var afterAnswer = await ReadJsonAsync<JsonElement>(answered);
        var first = afterAnswer.GetProperty("options").EnumerateArray().Single(o => o.GetProperty("id").GetGuid() == options[0]);
        first.GetProperty("yesCount").GetInt32().Should().Be(1);
        first.GetProperty("maybeCount").GetInt32().Should().Be(0);
        first.GetProperty("userAnswer").GetString().Should().Be("Yes");
        afterAnswer.GetProperty("canManage").GetBoolean().Should().BeFalse();

        // A member can't close someone else's poll; the organiser can.
        (await member.PostAsJsonAsync($"/api/v1/eventpolls/{pollId}/close", new { optionId = options[0] }, CT))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var close = await organiser.PostAsJsonAsync($"/api/v1/eventpolls/{pollId}/close", new { optionId = options[0] }, CT);
        close.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(close));
        (await ReadJsonAsync<JsonElement>(close)).GetProperty("chosenOptionId").GetGuid().Should().Be(options[0]);

        // Closed: answering is refused.
        (await member.PutAsJsonAsync($"/api/v1/eventpolls/{pollId}/options/{options[1]}/answer", new { answer = "No" }, CT))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Plan the event with the poll id: the poll gets linked.
        var start = DateTime.UtcNow.Date.AddDays(14).AddHours(18);
        using var form = new MultipartFormDataContent
        {
            { new StringContent(title), "Title" },
            { new StringContent("<p>Wanneer kan iedereen?</p>"), "Description" },
            { new StringContent(start.ToString("yyyy-MM-ddTHH:mm:ssZ")), "StartDateTime" },
            { new StringContent(start.AddHours(3).ToString("yyyy-MM-ddTHH:mm:ssZ")), "EndDateTime" },
            { new StringContent(pollId.ToString()), "PollId" },
        };
        var created = await organiser.PostAsync("/api/v1/events", form, CT);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(created));
        var eventId = (await ReadJsonAsync<JsonElement>(created)).GetProperty("id").GetGuid();

        var linked = await ReadJsonAsync<JsonElement>(await member.GetAsync($"/api/v1/eventpolls/{pollId}", CT));
        linked.GetProperty("eventId").GetGuid().Should().Be(eventId);
        linked.GetProperty("isClosed").GetBoolean().Should().BeTrue();

        // A second event from the same poll is refused.
        using var again = new MultipartFormDataContent
        {
            { new StringContent(title), "Title" },
            { new StringContent("<p>x</p>"), "Description" },
            { new StringContent(start.ToString("yyyy-MM-ddTHH:mm:ssZ")), "StartDateTime" },
            { new StringContent(start.AddHours(3).ToString("yyyy-MM-ddTHH:mm:ssZ")), "EndDateTime" },
            { new StringContent(pollId.ToString()), "PollId" },
        };
        (await organiser.PostAsync("/api/v1/events", again, CT)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [TestMethod]
    public async Task RolePoll_IsHiddenFromOtherMembers_AndListedForTheRole()
    {
        var role = await CreateRoleAsync();
        var (organiser, organiserUser) = await CreateAuthenticatedClientAsync(Roles.User);
        await AddToRoleAsync(organiserUser, role);
        var (outsider, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var title = $"Leiding {Guid.NewGuid():N}";
        var pollId = (await CreatePollAsync(await LoginAsync(organiserUser), PollBody(title, role))).GetProperty("id").GetGuid();

        (await outsider.GetAsync($"/api/v1/eventpolls/{pollId}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var outsiderList = await ReadJsonAsync<JsonElement>(await outsider.GetAsync("/api/v1/eventpolls?take=100", CT));
        outsiderList.GetProperty("items").EnumerateArray().Should().NotContain(p => p.GetProperty("id").GetGuid() == pollId);

        var list = await ReadJsonAsync<JsonElement>(await organiser.GetAsync("/api/v1/eventpolls?take=100", CT));
        list.GetProperty("items").EnumerateArray().Should().Contain(p => p.GetProperty("id").GetGuid() == pollId);
    }

    [TestMethod]
    public async Task Create_Invalid_Returns400()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var body = new { title = "Eén datum", options = new object[] { new { startDateTime = DateTime.UtcNow.AddDays(3) } } };

        (await client.PostAsJsonAsync("/api/v1/eventpolls", body, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Update_AndDelete_ByTheCreator()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var poll = await CreatePollAsync(organiser, PollBody("Oud"));
        var pollId = poll.GetProperty("id").GetGuid();
        var kept = poll.GetProperty("options")[0];

        var update = await organiser.PutAsJsonAsync($"/api/v1/eventpolls/{pollId}", new
        {
            title = "Nieuw",
            options = new object[]
            {
                new { id = kept.GetProperty("id").GetGuid(), startDateTime = kept.GetProperty("startDateTime").GetDateTime() },
                new { startDateTime = DateTime.UtcNow.AddDays(30) },
                new { startDateTime = DateTime.UtcNow.AddDays(31) }
            }
        }, CT);
        update.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(update));
        var updated = await ReadJsonAsync<JsonElement>(update);
        updated.GetProperty("title").GetString().Should().Be("Nieuw");
        updated.GetProperty("options").GetArrayLength().Should().Be(3);

        (await organiser.DeleteAsync($"/api/v1/eventpolls/{pollId}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await organiser.GetAsync($"/api/v1/eventpolls/{pollId}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
