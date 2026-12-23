using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>Invite links that skip approval, and opt-in birthdays.</summary>
[TestClass]
public class InviteAndBirthdayIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static string NewEmail() => $"inv-{Guid.NewGuid():N}"[..14] + "@example.com";

    private async Task<string> CreateInviteAsync(int? maxUses = null)
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var response = await admin.PostAsJsonAsync("/api/v1/invitelink", new { validDays = 3, maxUses, note = "Opkomst" }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        return (await ReadJsonAsync<JsonElement>(response)).GetProperty("code").GetString()!;
    }

    private async Task<HttpResponseMessage> RegisterAsync(string email, string? inviteCode) =>
        await AnonymousClient().PostAsJsonAsync("/api/v1/identity/register",
            new { email, userName = email, password = Password, name = "Nieuw", surname = "Lid", inviteCode }, CT);

    private async Task<IList<string>> RolesOfAsync(string email) =>
        await WithDbAsync(db => db.UserRoles
            .Where(ur => db.Users.Any(u => u.Id == ur.UserId && u.Email == email))
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
            .ToListAsync(CT));

    [TestMethod]
    public async Task Register_WithAWorkingInvite_GetsTheUserRoleStraightAway()
    {
        var code = await CreateInviteAsync(maxUses: 1);
        (await ReadJsonAsync<JsonElement>(await AnonymousClient().GetAsync($"/api/v1/invitelink/check/{code}", CT)))
            .GetProperty("valid").GetBoolean().Should().BeTrue();

        var email = NewEmail();
        var response = await RegisterAsync(email, code);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        (await RolesOfAsync(email)).Should().Contain(Roles.User);

        // Used up: the next registration with it is refused before an account exists.
        var second = NewEmail();
        var refused = await RegisterAsync(second, code);
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await WithDbAsync(db => db.Users.AnyAsync(u => u.Email == second, CT))).Should().BeFalse();
    }

    [TestMethod]
    public async Task Register_WithoutInvite_StaysPending()
    {
        var email = NewEmail();
        (await RegisterAsync(email, null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await RolesOfAsync(email)).Should().Equal(Roles.Guest);
    }

    [TestMethod]
    public async Task InviteLinks_AreForAdminsOnly_AndCanBeRevoked()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        (await member.GetAsync("/api/v1/invitelink", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var code = await CreateInviteAsync();
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var list = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/invitelink", CT));
        var link = list.EnumerateArray().Single(l => l.GetProperty("code").GetString() == code);
        (await admin.DeleteAsync($"/api/v1/invitelink/{link.GetProperty("id").GetGuid()}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await ReadJsonAsync<JsonElement>(await AnonymousClient().GetAsync($"/api/v1/invitelink/check/{code}", CT)))
            .GetProperty("valid").GetBoolean().Should().BeFalse();
    }

    [TestMethod]
    public async Task Birthday_IsSetAndClearedByTheMember()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var set = await client.PutAsJsonAsync("/api/v1/applicationuser/me/birthday", new { day = 12, month = 3 }, CT);
        set.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(set));
        var read = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/applicationuser/me/birthday", CT));
        read.GetProperty("day").GetInt32().Should().Be(12);
        read.GetProperty("month").GetInt32().Should().Be(3);

        (await client.PutAsJsonAsync("/api/v1/applicationuser/me/birthday", new { day = 31, month = 4 }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PutAsJsonAsync("/api/v1/applicationuser/me/birthday", new Dictionary<string, int?> { ["day"] = null, ["month"] = null }, CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        read = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/applicationuser/me/birthday", CT));
        read.GetProperty("day").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [TestMethod]
    public async Task TodaysBirthdays_ShowOnTheStripAndAnonymouslyAsFirstNames()
    {
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, SSSKL.Application.Util.DutchTime.Zone));
        (await client.PutAsJsonAsync("/api/v1/applicationuser/me/birthday", new { day = today.Day, month = today.Month }, CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var strip = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/today", CT));
        strip.GetProperty("birthdays").EnumerateArray().Select(b => b.GetProperty("userId").GetString()).Should().Contain(user.Id);

        var greetings = await AnonymousClient().GetAsync("/api/v1/today/birthdays", CT);
        greetings.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadJsonAsync<JsonElement>(greetings)).EnumerateArray()
            .Select(g => g.GetProperty("firstName").GetString()).Should().Contain(user.Name);
    }
}
