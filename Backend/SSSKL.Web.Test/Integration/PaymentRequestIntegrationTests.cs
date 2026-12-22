using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class PaymentRequestIntegrationTests : IntegrationTestBase
{
    private const string Url = "/api/v1/paymentrequest";

    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static string UniqueMobile() => "06" + Random.Shared.Next(10_000_000, 99_999_999);

    private async Task SetPhoneAsync(HttpClient admin, string userId, string phoneNumber)
    {
        var response = await admin.PutAsJsonAsync($"/api/v1/applicationuser/{userId}/phonenumber", new { phoneNumber }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
    }

    [TestMethod]
    public async Task SetPhoneNumber_NormalizesToE164_AndEmptyClearsIt_InvalidIs400()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User);

        var set = await admin.PutAsJsonAsync($"/api/v1/applicationuser/{member.Id}/phonenumber", new { phoneNumber = "06-1234 5678" }, CT);
        set.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(set));
        (await ReadJsonAsync<JsonElement>(set)).GetProperty("phoneNumber").GetString().Should().Be("+31612345678");

        var invalid = await admin.PutAsJsonAsync($"/api/v1/applicationuser/{member.Id}/phonenumber", new { phoneNumber = "bel me" }, CT);
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var cleared = await admin.PutAsJsonAsync($"/api/v1/applicationuser/{member.Id}/phonenumber", new { phoneNumber = "" }, CT);
        cleared.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(cleared));
        var stored = await WithDbAsync(db => db.Users.SingleAsync(u => u.Id == member.Id, CT));
        stored.PhoneNumber.Should().BeNull();
    }

    [TestMethod]
    public async Task Send_AsksWhatTheyOwe_ReportsWhoItCouldNotReach_AndShowsLastRequest()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var owes = await CreateUserAsync(Roles.User, saldo: -12.5m);
        var noPhone = await CreateUserAsync(Roles.User, saldo: -3m);
        var positive = await CreateUserAsync(Roles.User, saldo: 4m);
        var notOnWhatsApp = await CreateUserAsync(Roles.User, saldo: -1m);
        var owesPhone = UniqueMobile();
        var refusedPhone = UniqueMobile();
        await SetPhoneAsync(admin, owes.Id, owesPhone);
        await SetPhoneAsync(admin, positive.Id, UniqueMobile());
        await SetPhoneAsync(admin, notOnWhatsApp.Id, refusedPhone);
        _factory.WhatsApp.RefusedNumbers["+31" + refusedPhone[1..]] = true;

        var response = await admin.PostAsJsonAsync(Url,
            new { userIds = new[] { owes.Id, noPhone.Id, positive.Id, notOnWhatsApp.Id } }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var result = await ReadJsonAsync<JsonElement>(response);
        result.GetProperty("sentCount").GetInt32().Should().Be(1);
        result.GetProperty("failedCount").GetInt32().Should().Be(3);
        var errors = result.GetProperty("results").EnumerateArray()
            .ToDictionary(r => r.GetProperty("userId").GetString()!, r => r.GetProperty("error").GetString());
        errors[owes.Id].Should().BeNull();
        errors[noPhone.Id].Should().Be("Geen telefoonnummer.");
        errors[positive.Id].Should().Be("Saldo is niet negatief.");
        errors[notOnWhatsApp.Id].Should().Contain("niet bereikbaar");

        var sent = _factory.WhatsApp.Sent.Single(s => s.PhoneNumber == "+31" + owesPhone[1..]);
        sent.BodyParameters[0].Should().Be("Test");
        sent.BodyParameters[1].Should().Be(12.5m.ToString("C", System.Globalization.CultureInfo.GetCultureInfo("nl-NL")));
        sent.BodyParameters[2].Should().Contain("12,50").And.Contain("-");

        var audits = await WithDbAsync(db => db.AuditEntry.Where(a => a.Action == AuditActions.TopUpPaymentRequested).ToListAsync(CT));
        audits.Should().ContainSingle(a => a.TargetUserId == owes.Id);
        audits.Should().NotContain(a => a.TargetUserId == noPhone.Id || a.TargetUserId == notOnWhatsApp.Id);

        var overview = await ReadJsonAsync<JsonElement>(await admin.GetAsync(Url, CT));
        overview.GetProperty("configured").GetBoolean().Should().BeTrue();
        var members = overview.GetProperty("members").EnumerateArray().ToList();
        var owesRow = members.Single(m => m.GetProperty("userId").GetString() == owes.Id);
        owesRow.GetProperty("lastRequestedOn").ValueKind.Should().Be(JsonValueKind.String);
        owesRow.GetProperty("phoneNumber").GetString().Should().Be("+31" + owesPhone[1..]);
        members.Single(m => m.GetProperty("userId").GetString() == noPhone.Id)
            .GetProperty("lastRequestedOn").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [TestMethod]
    public async Task Send_WithFixedAmount_AsksThatFromEveryone()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User, saldo: 10m);
        var phone = UniqueMobile();
        await SetPhoneAsync(admin, member.Id, phone);

        var response = await admin.PostAsJsonAsync(Url, new { userIds = new[] { member.Id }, amount = 15m }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var item = (await ReadJsonAsync<JsonElement>(response)).GetProperty("results").EnumerateArray().Single();
        item.GetProperty("sent").GetBoolean().Should().BeTrue();
        item.GetProperty("amount").GetDecimal().Should().Be(15m);
        _factory.WhatsApp.Sent.Single(s => s.PhoneNumber == "+31" + phone[1..]).BodyParameters[1].Should().Contain("15,00");
    }

    [TestMethod]
    public async Task Send_ToKioskOrArchived_Is400()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var kiosk = await CreateUserAsync(Roles.Kiosk, saldo: -5m);

        var response = await admin.PostAsJsonAsync(Url, new { userIds = new[] { kiosk.Id } }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
