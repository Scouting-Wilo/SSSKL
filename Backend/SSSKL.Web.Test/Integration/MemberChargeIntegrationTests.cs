using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class MemberChargeIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task Charge_BooksNegativeTopUpsWithDescription_AuditsOnce_AndNotifiesEachMember()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var first = await CreateUserAsync(Roles.User, saldo: 30m);
        var second = await CreateUserAsync(Roles.User, saldo: 40m);
        var description = $"Contributie {Guid.NewGuid():N}"[..24];

        var response = await admin.PostAsJsonAsync("/api/v1/topup/charge",
            new { userIds = new[] { first.Id, second.Id }, amount = 25m, description, allowBelowMinimum = true }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var result = await ReadJsonAsync<JsonElement>(response);
        result.GetProperty("count").GetInt32().Should().Be(2);
        result.GetProperty("total").GetDecimal().Should().Be(50m);
        (await GetSaldoAsync(first.Id)).Should().Be(5m);
        (await GetSaldoAsync(second.Id)).Should().Be(15m);

        // The member sees it in their saldo history with the description
        var member = await LoginAsync(first);
        var personal = await ReadJsonAsync<JsonElement>(await member.GetAsync("/api/v1/topup/personal", CT));
        var item = personal.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("saldo").GetDecimal().Should().Be(-25m);
        item.GetProperty("description").GetString().Should().Be(description);

        var audits = await WithDbAsync(db => db.AuditEntry.Where(a => a.Action == AuditActions.TopUpBulkCharged && a.TargetName == description).ToListAsync(CT));
        audits.Should().ContainSingle().Which.Amount.Should().Be(-50m);

        var notifications = await WithDbAsync(db => db.Notification
            .Where(n => (n.UserId == first.Id || n.UserId == second.Id) && n.Message.Contains(description))
            .ToListAsync(CT));
        notifications.Should().HaveCount(2);
        notifications.Should().OnlyContain(n => n.Message.StartsWith("€ 25,00 in rekening gebracht"));
    }

    [TestMethod]
    public async Task Charge_BelowMinimumWithoutConfirmation_Returns409AndBooksNothing_PreviewListsThem()
    {
        await SeedGlobalSettingAsync(GlobalSettingsKeys.MinimumSaldo, "-10");
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var rich = await CreateUserAsync(Roles.User, saldo: 50m);
        var poor = await CreateUserAsync(Roles.User, saldo: 0m);
        var body = new { userIds = new[] { rich.Id, poor.Id }, amount = 20m, description = "Kamp" };

        var preview = await admin.PostAsJsonAsync("/api/v1/topup/charge/preview", body, CT);
        preview.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(preview));
        var previewJson = await ReadJsonAsync<JsonElement>(preview);
        previewJson.GetProperty("belowMinimumCount").GetInt32().Should().Be(1);
        previewJson.GetProperty("minimumSaldo").GetDecimal().Should().Be(-10m);
        var below = previewJson.GetProperty("members").EnumerateArray().First();
        below.GetProperty("userId").GetString().Should().Be(poor.Id);
        below.GetProperty("newSaldo").GetDecimal().Should().Be(-20m);

        var response = await admin.PostAsJsonAsync("/api/v1/topup/charge", body, CT);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict, await Describe(response));
        (await GetSaldoAsync(rich.Id)).Should().Be(50m);
        (await GetSaldoAsync(poor.Id)).Should().Be(0m);
    }

    [TestMethod]
    public async Task Charge_IneligibleOrInvalid_Returns400()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User, saldo: 10m);
        var kiosk = await CreateUserAsync(Roles.Kiosk);
        var pending = await CreateUserAsync(Roles.Guest);

        foreach (var id in new[] { kiosk.Id, pending.Id, "does-not-exist" })
        {
            var response = await admin.PostAsJsonAsync("/api/v1/topup/charge",
                new { userIds = new[] { member.Id, id }, amount = 5m, description = "Test", allowBelowMinimum = true }, CT);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, id);
        }

        (await admin.PostAsJsonAsync("/api/v1/topup/charge",
            new { userIds = new[] { member.Id }, amount = 1001m, description = "Test" }, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync("/api/v1/topup/charge",
            new { userIds = new[] { member.Id }, amount = 5m, description = " " }, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetSaldoAsync(member.Id)).Should().Be(10m);
    }

    [TestMethod]
    public async Task Charge_AsUser_Returns403()
    {
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);

        var response = await client.PostAsJsonAsync("/api/v1/topup/charge",
            new { userIds = new[] { user.Id }, amount = 5m, description = "Test" }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await GetSaldoAsync(user.Id)).Should().Be(10m);
    }
}
