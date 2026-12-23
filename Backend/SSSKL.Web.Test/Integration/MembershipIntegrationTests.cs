using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Registrations;
using SSSKL.Web.Test.Integration.Infrastructure;
using SSSKL.Web.Test.Integration.Infrastructure.Fakes;

namespace SSSKL.Web.Test.Integration;

/// <summary>
/// Self-registered accounts (Guest only) wait for approval and only reach their own account; review accounts
/// (Reviewer only) can look but not change (Registrations/MembershipFilter).
/// </summary>
[TestClass]
public class MembershipIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<JsonElement> GetMeAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/applicationuser/me", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        return await ReadJsonAsync<JsonElement>(response);
    }

    private async Task ShouldBeRefused(HttpResponseMessage response, string code)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, await Describe(response));
        var problem = await ReadJsonAsync<JsonElement>(response);
        problem.GetProperty("code").GetString().Should().Be(code);
        problem.GetProperty("detail").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [TestMethod]
    public async Task PendingGuest_IsRefusedMemberData()
    {
        var (guest, _) = await CreateAuthenticatedClientAsync(Roles.Guest);

        await ShouldBeRefused(await guest.GetAsync("/api/v1/applicationuser", CT), MembershipFilter.PendingCode);
        await ShouldBeRefused(await guest.GetAsync("/api/v1/events", CT), MembershipFilter.PendingCode);
        await ShouldBeRefused(await guest.GetAsync("/api/v1/topup/personal", CT), MembershipFilter.PendingCode);
    }

    [TestMethod]
    public async Task PendingGuest_KeepsTheirOwnAccountAndThePublicEndpoints()
    {
        var (guest, _) = await CreateAuthenticatedClientAsync(Roles.Guest);

        var me = await GetMeAsync(guest);
        me.GetProperty("membershipPending").GetBoolean().Should().BeTrue();
        me.GetProperty("readOnly").GetBoolean().Should().BeFalse();

        (await guest.GetAsync("/api/v1/notifications/unread-count", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await guest.GetAsync("/api/v1/notifications/preferences", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await guest.GetAsync("/api/v1/globalsettings/public/turnstile", CT)).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
        (await guest.GetAsync("/api/v1/public/version", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        var update = await guest.PutAsJsonAsync("/api/v1/applicationuser/me", new { name = "Nieuwe", surname = "Naam" }, CT);
        update.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(update));
    }

    [TestMethod]
    public async Task ApprovedGuest_IsLetThroughWithTheSameToken()
    {
        var guest = await CreateUserAsync(Roles.Guest);
        var client = await LoginAsync(guest);
        (await client.GetAsync("/api/v1/applicationuser", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await AddToRoleAsync(guest, Roles.User);

        // The filter checks the database, so the old token (roles Guest) doesn't hold the member back.
        (await client.GetAsync("/api/v1/applicationuser", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetMeAsync(client)).GetProperty("membershipPending").GetBoolean().Should().BeFalse();
    }

    [TestMethod]
    public async Task AdminApprovingAGuest_TellsThemInTheAppAndByEmail()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var guest = await CreateUserAsync(Roles.Guest);

        var response = await admin.PutAsJsonAsync($"/api/v1/applicationuser/{guest.Id}",
            new { roles = new[] { Roles.Guest, Roles.User }, emailConfirmed = true, phoneNumberConfirmed = false }, CT);
        response.IsSuccessStatusCode.Should().BeTrue(await Describe(response));

        var notifications = await WithDbAsync(db => Task.FromResult(db.Notification.Where(n => n.UserId == guest.Id).ToList()));
        notifications.Should().ContainSingle(n => n.Title == "Je account is goedgekeurd" && n.LinkUri == "/pos");
        Factory.Push.Sent.Should().Contain(p => p.UserId == guest.Id && p.Title == "Je account is goedgekeurd");
        Factory.Emails.Sent.Should().Contain(e => e.Kind == FakeEmailSender.Member && e.To == guest.Email && e.Content.Contains("/pos"));
    }

    [TestMethod]
    public async Task Member_IsUnaffected()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await member.GetAsync("/api/v1/applicationuser", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await GetMeAsync(member);
        me.GetProperty("membershipPending").GetBoolean().Should().BeFalse();
        me.GetProperty("readOnly").GetBoolean().Should().BeFalse();
    }

    [TestMethod]
    public async Task Reviewer_CanReadButNotWrite()
    {
        var product = await SeedProductAsync(price: 1m, stock: 5);
        var (reviewer, user) = await CreateAuthenticatedClientAsync(Roles.Reviewer, saldo: 10m);

        (await reviewer.GetAsync("/api/v1/applicationuser", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reviewer.GetAsync("/api/v1/events", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await reviewer.GetAsync("/api/v1/quote", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await GetMeAsync(reviewer);
        me.GetProperty("readOnly").GetBoolean().Should().BeTrue();
        me.GetProperty("membershipPending").GetBoolean().Should().BeFalse();

        var order = await reviewer.PostAsJsonAsync("/api/v1/order",
            new { products = new[] { product.Id }, users = new[] { Guid.Parse(user.Id) }, amount = 1, split = false }, CT);
        order.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await ShouldBeRefused(await reviewer.PostAsJsonAsync("/api/v1/quote", new { text = "Hoi", authorIds = Array.Empty<string>() }, CT),
            MembershipFilter.ReadOnlyCode);
        (await GetStockAsync(product.Id)).Should().Be(5);
    }

    [TestMethod]
    public async Task Reviewer_CanStillManageAndDeleteTheirOwnAccount()
    {
        var (reviewer, user) = await CreateAuthenticatedClientAsync(Roles.Reviewer);

        (await reviewer.PutAsJsonAsync("/api/v1/applicationuser/me", new { name = "Apple" }, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        var delete = await reviewer.DeleteAsync("/api/v1/applicationuser/me", CT);

        delete.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(delete));
        (await WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id, CT))).ArchivedOn.Should().NotBeNull();
    }

    [TestMethod]
    public async Task ReviewerIsLeftOutOfThePosList()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var reviewer = await CreateUserAsync(Roles.Reviewer);

        var body = await ReadJsonAsync<JsonElement>(await member.GetAsync("/api/v1/applicationuser?take=1000", CT));

        body.GetProperty("items").EnumerateArray().Select(u => u.GetProperty("id").GetString()).Should().NotContain(reviewer.Id);
    }

    [TestMethod]
    public async Task ConfirmingANewRegistration_NotifiesTheAdmins()
    {
        var admin = await CreateUserAsync(Roles.Admin);
        var email = $"reg-{Guid.NewGuid():N}"[..12] + "@example.com";
        var client = AnonymousClient();
        var register = await client.PostAsJsonAsync("/api/v1/identity/register",
            new { email, userName = email, password = Password, name = "Kees", surname = "Nieuw" }, CT);
        register.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(register));

        var link = Factory.Emails.LastFor(email, FakeEmailSender.Confirm)!.Content;
        var query = FakeEmailSender.Query(link);
        (await client.GetAsync($"/api/v1/identity/confirmEmail?userId={query["userId"]}&code={query["code"]}", CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var notification = await PollAsync(
            () => WithDbAsync(db => db.Notification.AsNoTracking()
                .FirstOrDefaultAsync(n => n.UserId == admin.Id && n.Title == "Nieuwe registratie", CT)),
            n => n != null);
        notification!.Message.Should().Be("Nieuwe registratie: Kees Nieuw wacht op goedkeuring.");
        notification.LinkUri.Should().Be("/admin/users");
    }
}
