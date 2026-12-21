using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class ProductWishIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..30];

    private async Task<JsonElement> CreateAsync(HttpClient client, string name, string? note = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/productwish", new { name, note }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        return await ReadJsonAsync<JsonElement>(response);
    }

    private async Task<JsonElement?> FindAsync(HttpClient client, Guid id, string status = "open")
    {
        var list = await client.GetFromJsonAsync<JsonElement>($"/api/v1/productwish?status={status}", CT);
        foreach (var item in list.GetProperty("items").EnumerateArray())
        {
            if (item.GetProperty("id").GetGuid() == id) return item;
        }
        return null;
    }

    [TestMethod]
    public async Task Create_CountsTheCreatorsVote_AndOthersCanUpvoteOnce()
    {
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var created = await CreateAsync(creator, UniqueName("Club-Mate"), "  Lekker fris  ");
        var id = created.GetProperty("id").GetGuid();
        created.GetProperty("voteCount").GetInt32().Should().Be(1);
        created.GetProperty("hasVoted").GetBoolean().Should().BeTrue();
        created.GetProperty("note").GetString().Should().Be("Lekker fris");
        created.GetProperty("canDelete").GetBoolean().Should().BeTrue();

        var voted = await ReadJsonAsync<JsonElement>(await other.PostAsync($"/api/v1/productwish/{id}/vote", null, CT));
        voted.GetProperty("voteCount").GetInt32().Should().Be(2);
        voted.GetProperty("hasVoted").GetBoolean().Should().BeTrue();
        voted.GetProperty("canDelete").GetBoolean().Should().BeFalse();

        var unvoted = await ReadJsonAsync<JsonElement>(await other.PostAsync($"/api/v1/productwish/{id}/vote", null, CT));
        unvoted.GetProperty("voteCount").GetInt32().Should().Be(1);
        unvoted.GetProperty("hasVoted").GetBoolean().Should().BeFalse();

        var listed = await FindAsync(other, id);
        listed.Should().NotBeNull();
        listed!.Value.GetProperty("createdByName").GetString().Should().NotBeNullOrEmpty();
    }

    [TestMethod]
    public async Task List_PutsTheMostVotedFirst()
    {
        var (a, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (b, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (c, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var low = (await CreateAsync(a, UniqueName("Laag"))).GetProperty("id").GetGuid();
        var high = (await CreateAsync(a, UniqueName("Hoog"))).GetProperty("id").GetGuid();
        await b.PostAsync($"/api/v1/productwish/{high}/vote", null, CT);
        await c.PostAsync($"/api/v1/productwish/{high}/vote", null, CT);

        var list = await a.GetFromJsonAsync<JsonElement>("/api/v1/productwish", CT);
        var ids = list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        ids.IndexOf(high).Should().BeLessThan(ids.IndexOf(low));
        list.GetProperty("canManage").GetBoolean().Should().BeFalse();
    }

    [TestMethod]
    public async Task Create_RefusesADuplicateOpenWish_CaseInsensitive()
    {
        var (a, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (b, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var name = UniqueName("Tonic");
        await CreateAsync(a, name);

        var response = await b.PostAsJsonAsync("/api/v1/productwish", new { name = name.ToUpperInvariant() }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [TestMethod]
    public async Task Create_RefusesAnEmptyName()
    {
        var (a, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var response = await a.PostAsJsonAsync("/api/v1/productwish", new { name = "   " }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Delete_OnlyTheCreatorOrAnAdmin()
    {
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var mine = (await CreateAsync(creator, UniqueName("Mijn"))).GetProperty("id").GetGuid();
        var second = (await CreateAsync(creator, UniqueName("Tweede"))).GetProperty("id").GetGuid();

        (await other.DeleteAsync($"/api/v1/productwish/{mine}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await creator.DeleteAsync($"/api/v1/productwish/{mine}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.DeleteAsync($"/api/v1/productwish/{second}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await FindAsync(creator, mine)).Should().BeNull();
        (await FindAsync(creator, second)).Should().BeNull();
    }

    [TestMethod]
    public async Task SetStatus_Added_NotifiesVoters_AndClosesVoting()
    {
        var (creator, creatorUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var (voter, voterUser) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var name = UniqueName("Bitter lemon");
        var id = (await CreateAsync(creator, name)).GetProperty("id").GetGuid();
        await voter.PostAsync($"/api/v1/productwish/{id}/vote", null, CT);

        var response = await admin.PutAsJsonAsync($"/api/v1/productwish/{id}/status", new { status = "added" }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var dto = await ReadJsonAsync<JsonElement>(response);
        dto.GetProperty("status").GetString().Should().Be("added");
        dto.GetProperty("statusChangedOn").ValueKind.Should().Be(JsonValueKind.String);

        (await FindAsync(creator, id)).Should().BeNull();
        (await FindAsync(creator, id, "added")).Should().NotBeNull();
        (await FindAsync(creator, id, "all")).Should().NotBeNull();

        (await voter.PostAsync($"/api/v1/productwish/{id}/vote", null, CT)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await creator.DeleteAsync($"/api/v1/productwish/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var notified = await WithDbAsync(db => db.Notification
            .Where(n => n.LinkUri == "/product-wishes" && n.Message.Contains(name))
            .Select(n => n.UserId).ToListAsync(CT));
        notified.Should().BeEquivalentTo([creatorUser.Id, voterUser.Id]);

        var audited = await WithDbAsync(db => db.AuditEntry.AnyAsync(a => a.Action == AuditActions.ProductWishStatusChanged && a.TargetName == name, CT));
        audited.Should().BeTrue();
    }

    [TestMethod]
    public async Task SetStatus_RefusesAnUnknownStatus()
    {
        var (creator, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var id = (await CreateAsync(creator, UniqueName("Onbekend"))).GetProperty("id").GetGuid();

        var response = await admin.PutAsJsonAsync($"/api/v1/productwish/{id}/status", new { status = "later" }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Admin_SeesCanManage()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var list = await admin.GetFromJsonAsync<JsonElement>("/api/v1/productwish?status=all", CT);
        list.GetProperty("canManage").GetBoolean().Should().BeTrue();
    }
}
