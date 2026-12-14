using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>Admin actions end up in the audit log with the signed-in admin as the actor.</summary>
[TestClass]
public class AuditIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<JsonElement> GetAuditAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/v1/audit?{query}", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        return await ReadJsonAsync<JsonElement>(response);
    }

    [TestMethod]
    public async Task TopUp_IsRecordedWithTheAdminAsActor()
    {
        var (admin, adminUser) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User, saldo: 0m);

        var response = await admin.PostAsJsonAsync("/api/v1/topup", new { userName = member.UserName, saldo = 25.00m }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));

        var page = await GetAuditAsync(admin, $"category=TopUp&userId={member.Id}");
        page.GetProperty("totalCount").GetInt32().Should().Be(1);
        var entry = page.GetProperty("items")[0];
        entry.GetProperty("action").GetString().Should().Be(AuditActions.TopUpCreated);
        entry.GetProperty("category").GetString().Should().Be("TopUp");
        entry.GetProperty("actorId").GetString().Should().Be(adminUser.Id);
        entry.GetProperty("actorName").GetString().Should().Be(adminUser.UserName);
        entry.GetProperty("targetUserName").GetString().Should().Be(member.UserName);
        entry.GetProperty("amount").GetDecimal().Should().Be(25.00m);
    }

    [TestMethod]
    public async Task AdminUserUpdate_RecordsTheChangedRolesButNotThePassword()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User);

        var response = await admin.PutAsJsonAsync($"/api/v1/applicationuser/{member.Id}",
            new { roles = new[] { Roles.User, Roles.Kiosk }, password = "N3w-Passw0rd!x", emailConfirmed = true, phoneNumberConfirmed = false }, CT);
        response.IsSuccessStatusCode.Should().BeTrue(await Describe(response));

        var page = await GetAuditAsync(admin, $"category=User&userId={member.Id}");
        var entry = page.GetProperty("items")[0];
        entry.GetProperty("action").GetString().Should().Be(AuditActions.UserUpdated);
        var after = entry.GetProperty("after").GetString()!;
        after.Should().Contain(Roles.Kiosk).And.Contain("\"passwordReset\":true").And.NotContain("N3w-Passw0rd");
    }

    [TestMethod]
    public async Task NonAdmin_CannotReadTheLog()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await client.GetAsync("/api/v1/audit", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task UnknownCategory_IsABadRequest()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        var response = await admin.GetAsync("/api/v1/audit?category=Nope", CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
