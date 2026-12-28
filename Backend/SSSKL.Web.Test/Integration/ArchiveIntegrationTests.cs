using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>Deleting an account archives (anonymises) it; orders, top-ups and the saldo stay.</summary>
[TestClass]
public class ArchiveIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private Task<HttpResponseMessage> LoginRequestAsync(string userName) =>
        AnonymousClient().PostAsJsonAsync("/api/v1/identity/login", new { userName, password = Password }, CT);

    [TestMethod]
    public async Task DeleteMe_WithSaldo_IsRefusedWith409AndADutchMessage()
    {
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: -3m);

        var response = await client.DeleteAsync("/api/v1/applicationuser/me", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await ReadJsonAsync<JsonElement>(response);
        problem.GetProperty("detail").GetString().Should().Be("Je saldo moet op € 0,00 staan voordat je je account kunt verwijderen.");
        (await WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id, CT))).ArchivedOn.Should().BeNull();
    }

    [TestMethod]
    public async Task DeleteMe_WithZeroSaldo_ArchivesAndKeepsTheOrders()
    {
        var product = await SeedProductAsync(price: 1m, stock: 5);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 1m);
        var order = await client.PostAsJsonAsync("/api/v1/order",
            new { products = new[] { product.Id }, users = new[] { Guid.Parse(user.Id) }, amount = 1, split = false }, CT);
        order.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(order));
        (await GetSaldoAsync(user.Id)).Should().Be(0m);

        var response = await client.DeleteAsync("/api/v1/applicationuser/me", CT);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));
        var archived = await WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id, CT));
        archived.ArchivedOn.Should().NotBeNull();
        archived.Name.Should().Be("Oud-lid");
        archived.Email.Should().BeNull();
        archived.UserName.Should().StartWith("archived-");
        archived.PasswordHash.Should().BeNull();
        (await WithDbAsync(db => db.Order.CountAsync(o => o.User.Id == user.Id, CT))).Should().Be(1);
        (await WithDbAsync(db => db.UserRoles.CountAsync(r => r.UserId == user.Id, CT))).Should().Be(0);

        // The old session and the old credentials no longer work.
        (await client.GetAsync("/api/v1/applicationuser/me", CT)).StatusCode.Should().NotBe(HttpStatusCode.OK);
        (await LoginRequestAsync(user.UserName!)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task AdminDelete_WithDebt_ArchivesAndShowsTheAccountInTheAdminList()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var debtor = await CreateUserAsync(Roles.User, saldo: -25m);

        var response = await admin.DeleteAsync($"/api/v1/applicationuser/{debtor.Id}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));
        (await GetSaldoAsync(debtor.Id)).Should().Be(-25m);

        var adminList = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/applicationuser/admin?take=1000", CT));
        var row = adminList.GetProperty("items").EnumerateArray().Single(u => u.GetProperty("id").GetString() == debtor.Id);
        row.GetProperty("archivedOn").ValueKind.Should().Be(JsonValueKind.String);
        row.GetProperty("fullName").GetString().Should().Be("Oud-lid");

        var memberList = await ReadJsonAsync<JsonElement>(await member.GetAsync("/api/v1/applicationuser?take=1000", CT));
        memberList.GetProperty("items").EnumerateArray().Select(u => u.GetProperty("id").GetString()).Should().NotContain(debtor.Id);

        (await admin.DeleteAsync($"/api/v1/applicationuser/{debtor.Id}", CT)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [TestMethod]
    public async Task AdminDelete_PendingRegistration_DeletesTheAccountForGood()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var guest = await CreateUserAsync(Roles.Guest);

        var response = await admin.DeleteAsync($"/api/v1/applicationuser/{guest.Id}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));
        (await WithDbAsync(db => db.Users.AsNoTracking().AnyAsync(u => u.Id == guest.Id, CT))).Should().BeFalse();
        (await WithDbAsync(db => db.UserRoles.CountAsync(r => r.UserId == guest.Id, CT))).Should().Be(0);
    }

    [TestMethod]
    public async Task AdminList_FlagsPendingAccounts()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var guest = await CreateUserAsync(Roles.Guest);

        var adminList = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/applicationuser/admin?take=1000", CT));

        var row = adminList.GetProperty("items").EnumerateArray().Single(u => u.GetProperty("id").GetString() == guest.Id);
        row.GetProperty("membershipPending").GetBoolean().Should().BeTrue();
        row.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).Should().Equal(Roles.Guest);
    }

    [TestMethod]
    public async Task AdminList_CarriesEachAccountsRoles()
    {
        // The bulk charge page ("Leden belasten") picks members and roles from these.
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User);

        var adminList = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/applicationuser/admin?take=1000", CT));

        var row = adminList.GetProperty("items").EnumerateArray().Single(u => u.GetProperty("id").GetString() == member.Id);
        row.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).Should().Equal(Roles.User);
        row.GetProperty("membershipPending").GetBoolean().Should().BeFalse();
    }

    [TestMethod]
    public async Task PersonalData_StillDownloadsForActiveUsers()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await client.PostAsync("/api/v1/applicationuser/me/personaldata", null, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
    }
}
