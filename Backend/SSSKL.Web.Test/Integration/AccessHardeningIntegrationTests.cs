using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;
using SSSKL.Web.Test.Integration.Infrastructure.Fakes;

namespace SSSKL.Web.Test.Integration;

/// <summary>
/// Role-restricted events stay hidden on every route, admins without a second factor get no admin powers through
/// member endpoints, and account changes that could hand over an account need the password (and, for 2FA, a second factor).
/// </summary>
[TestClass]
public class AccessHardeningIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) =>
        _factory = new SssklWebApplicationFactory().WithSetting("Security:RequireAdminSecondFactor", "true");

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<HttpClient> AdminWithSecondFactorAsync()
    {
        // Signed in first: with 2FA on, a password login would ask for the code
        var admin = await CreateUserAsync(Roles.Admin);
        var client = await LoginAsync(admin);
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await userManager.SetTwoFactorEnabledAsync((await userManager.FindByIdAsync(admin.Id))!, true);
        }
        return client;
    }

    private async Task<Guid> CreateRestrictedEventAsync(string role)
    {
        var organiser = await AdminWithSecondFactorAsync();
        var start = DateTime.UtcNow.Date.AddDays(7).AddHours(19);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Leidingoverleg"), "Title" },
            { new StringContent("<p>Alleen leiding</p>"), "Description" },
            { new StringContent(start.ToString("yyyy-MM-ddTHH:mm:ssZ")), "StartDateTime" },
            { new StringContent(start.AddHours(2).ToString("yyyy-MM-ddTHH:mm:ssZ")), "EndDateTime" },
            { new StringContent(role), "RequiredRoles" },
        };
        var response = await organiser.PostAsync("/api/v1/events", form, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        var id = (await ReadJsonAsync<JsonElement>(response)).GetProperty("id").GetGuid();

        (await organiser.PostAsJsonAsync("/api/v1/reactions/toggle", new { targetId = id, targetType = "Event", content = "alleen voor leiding" }, CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        return id;
    }

    [TestMethod]
    public async Task RestrictedEvent_IsHiddenFromOthersOnEveryRoute()
    {
        var role = await CreateRoleAsync();
        var id = await CreateRestrictedEventAsync(role);
        var anonymous = AnonymousClient();
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await anonymous.GetStringAsync($"/api/v1/events/public?requiredRole={role}", CT)).Should().NotContain(id.ToString());
        (await member.GetStringAsync($"/api/v1/events?requiredRole={role}", CT)).Should().NotContain(id.ToString());
        (await anonymous.GetAsync($"/api/v1/events/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await member.GetAsync($"/api/v1/events/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await anonymous.GetAsync($"/api/v1/events/{id}/calendar", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await anonymous.GetFromJsonAsync<JsonElement[]>($"/api/v1/reactions/{id}/Event", CT)).Should().BeEmpty();
        (await member.GetStringAsync("/api/v1/reactions/timeline?take=50", CT)).Should().NotContain("alleen voor leiding");

        using var crawler = new HttpRequestMessage(HttpMethod.Get, $"/share/events/{id}");
        crawler.Headers.UserAgent.ParseAdd("WhatsApp/2.23.20.0");
        var share = await anonymous.SendAsync(crawler, CT);
        share.StatusCode.Should().Be(HttpStatusCode.Redirect, "a restricted event gets no preview page");
    }

    [TestMethod]
    public async Task RestrictedEvent_IsVisibleToItsRole()
    {
        var role = await CreateRoleAsync();
        var id = await CreateRestrictedEventAsync(role);
        var insider = await CreateUserAsync(Roles.User);
        await AddToRoleAsync(insider, role);
        var client = await LoginAsync(insider);

        (await client.GetAsync($"/api/v1/events/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/v1/events/{id}/calendar", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetStringAsync($"/api/v1/events?requiredRole={role}", CT)).Should().Contain(id.ToString());
        (await client.GetFromJsonAsync<JsonElement[]>($"/api/v1/reactions/{id}/Event", CT)).Should().ContainSingle();
    }

    [TestMethod]
    public async Task AdminWithoutSecondFactor_CannotUseAdminPowersOnMemberEndpoints()
    {
        var product = await SeedProductAsync();
        var (member, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10);
        (await member.PostAsJsonAsync("/api/v1/order", new { products = new[] { product.Id }, users = new[] { Guid.Parse(user.Id) }, amount = 1 }, CT))
            .EnsureSuccessStatusCode();
        var orderId = await WithDbAsync(db => db.Order.Where(o => o.User.Id == user.Id).Select(o => o.Id).SingleAsync(CT));

        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        (await admin.DeleteAsync($"/api/v1/order/{orderId}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var me = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/applicationuser/me", CT));
        me.GetProperty("secondFactorRequired").GetBoolean().Should().BeTrue();

        // Role lookups inside handlers drop the Admin role too: restricted events stay hidden
        var eventId = await CreateRestrictedEventAsync(await CreateRoleAsync());
        (await admin.GetAsync($"/api/v1/events/{eventId}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var withSecondFactor = await AdminWithSecondFactorAsync();
        (await withSecondFactor.DeleteAsync($"/api/v1/order/{orderId}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await withSecondFactor.GetAsync($"/api/v1/events/{eventId}", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    public async Task EmailChange_NeedsThePassword_AndKeepsTheUserName()
    {
        var user = await CreateUserAsync(Roles.User, userName: "naam" + Guid.NewGuid().ToString("N")[..8]);
        var client = await LoginAsync(user);
        var newEmail = $"nieuw-{Guid.NewGuid():N}"[..14] + "@example.com";

        var withoutPassword = await client.PostAsJsonAsync("/api/v1/identity/manage/info", new { newEmail }, CT);
        withoutPassword.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await withoutPassword.Content.ReadAsStringAsync(CT)).Should().Contain("ReauthenticationRequired");
        (await client.PostAsJsonAsync("/api/v1/identity/manage/info", new { newEmail, oldPassword = "Wrong-Passw0rd!" }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var changed = await client.PostAsJsonAsync("/api/v1/identity/manage/info", new { newEmail, oldPassword = Password }, CT);
        changed.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(changed));

        var link = HttpUtility.HtmlDecode(Factory.Emails.Sent.Last(e => e.Kind == FakeEmailSender.Confirm && e.To == newEmail).Content);
        var query = HttpUtility.ParseQueryString(new Uri(link).Query);
        var confirm = await AnonymousClient().GetAsync(
            $"/api/v1/identity/confirmEmail?userId={Uri.EscapeDataString(query["userId"]!)}&code={Uri.EscapeDataString(query["code"]!)}&changedEmail={Uri.EscapeDataString(query["changedEmail"]!)}", CT);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(confirm));

        var stored = await WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id, CT));
        stored.Email.Should().Be(newEmail);
        stored.UserName.Should().Be(user.UserName, "the address must not become the public user name");
    }

    [TestMethod]
    public async Task TurningTwoFactorOff_NeedsThePasswordAndASecondFactor()
    {
        var user = await CreateUserAsync(Roles.User);
        var client = await LoginAsync(user);
        string[] recoveryCodes;
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var stored = (await userManager.FindByIdAsync(user.Id))!;
            await userManager.SetTwoFactorEnabledAsync(stored, true);
            recoveryCodes = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(stored, 3))!.ToArray();
        }

        foreach (var request in new object[]
                 {
                     new { enable = false },
                     new { resetSharedKey = true },
                     new { resetRecoveryCodes = true },
                     new { enable = false, twoFactorCode = recoveryCodes[0] },
                     new { enable = false, password = Password },
                     new { enable = false, password = Password, twoFactorCode = "000000" },
                     new { enable = false, password = "wrong-" + Password, twoFactorCode = recoveryCodes[1] },
                 })
        {
            var refused = await client.PostAsJsonAsync("/api/v1/identity/manage/2fa", request, CT);
            refused.StatusCode.Should().Be(HttpStatusCode.BadRequest, JsonSerializer.Serialize(request));
        }
        (await WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id, CT))).TwoFactorEnabled.Should().BeTrue();

        var off = await client.PostAsJsonAsync("/api/v1/identity/manage/2fa", new { enable = false, password = Password, twoFactorCode = recoveryCodes[2] }, CT);
        off.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(off));
        (await WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id, CT))).TwoFactorEnabled.Should().BeFalse();

        // Reading the status (what the app does) still needs nothing
        (await client.PostAsJsonAsync("/api/v1/identity/manage/2fa", new { }, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<string[]> TurnOnTwoFactorAsync(string userId, bool removePassword = false)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var stored = (await userManager.FindByIdAsync(userId))!;
        if (removePassword) (await userManager.RemovePasswordAsync(stored)).Succeeded.Should().BeTrue();
        await userManager.ResetAuthenticatorKeyAsync(stored);
        await userManager.SetTwoFactorEnabledAsync(stored, true);
        return (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(stored, 3))!.ToArray();
    }

    [TestMethod]
    public async Task AuthenticatorKey_IsOnlyHandedOutWhileTwoFactorIsOff()
    {
        var user = await CreateUserAsync(Roles.User);
        var client = await LoginAsync(user);

        var setup = await ReadJsonAsync<JsonElement>(await client.PostAsJsonAsync("/api/v1/identity/manage/2fa", new { }, CT));
        setup.GetProperty("isTwoFactorEnabled").GetBoolean().Should().BeFalse();
        setup.GetProperty("sharedKey").GetString().Should().NotBeNullOrEmpty("setting 2FA up needs the key");

        await TurnOnTwoFactorAsync(user.Id);

        var status = await ReadJsonAsync<JsonElement>(await client.PostAsJsonAsync("/api/v1/identity/manage/2fa", new { }, CT));
        status.GetProperty("isTwoFactorEnabled").GetBoolean().Should().BeTrue();
        status.GetProperty("sharedKey").GetString().Should().BeEmpty("a session alone must not get the authenticator's secret");
    }

    [TestMethod]
    public async Task AddingAPasskey_NeedsThePassword()
    {
        var user = await CreateUserAsync(Roles.User);
        var client = await LoginAsync(user);

        var plain = await client.GetAsync("/api/v1/identity/PasskeyCreationOptions", CT);
        plain.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await plain.Content.ReadAsStringAsync(CT)).Should().Contain("ReauthenticationRequired");
        (await client.PostAsJsonAsync("/api/v1/identity/PasskeyCreationOptions", new { }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/v1/identity/PasskeyCreationOptions", new { password = "wrong-" + Password }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var options = await client.PostAsJsonAsync("/api/v1/identity/PasskeyCreationOptions", new { password = Password }, CT);
        options.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(options));
        (await ReadJsonAsync<JsonElement>(options)).TryGetProperty("challenge", out _).Should().BeTrue();

        var info = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/identity/manage/info", CT));
        info.GetProperty("hasPassword").GetBoolean().Should().BeTrue();
    }

    [TestMethod]
    public async Task AddingAPasskey_WithTwoFactorOn_AlsoNeedsASecondFactor()
    {
        var user = await CreateUserAsync(Roles.User);
        var client = await LoginAsync(user);
        var recoveryCodes = await TurnOnTwoFactorAsync(user.Id);

        (await client.PostAsJsonAsync("/api/v1/identity/PasskeyCreationOptions", new { password = Password }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/v1/identity/PasskeyCreationOptions", new { twoFactorCode = recoveryCodes[0] }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var options = await client.PostAsJsonAsync("/api/v1/identity/PasskeyCreationOptions", new { password = Password, twoFactorCode = recoveryCodes[1] }, CT);
        options.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(options));
    }

    [TestMethod]
    public async Task EmailChange_WithoutAPassword_NeedsASecondFactor()
    {
        var user = await CreateUserAsync(Roles.User);
        var client = await LoginAsync(user);
        var recoveryCodes = await TurnOnTwoFactorAsync(user.Id, removePassword: true);
        var newEmail = $"zonder-{Guid.NewGuid():N}"[..15] + "@example.com";

        var info = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/identity/manage/info", CT));
        info.GetProperty("hasPassword").GetBoolean().Should().BeFalse("the SPA then confirms with a passkey");

        var refused = await client.PostAsJsonAsync("/api/v1/identity/manage/info", new { newEmail }, CT);
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync(CT)).Should().Contain("ReauthenticationRequired");

        var changed = await client.PostAsJsonAsync("/api/v1/identity/manage/info", new { newEmail, twoFactorCode = recoveryCodes[0] }, CT);
        changed.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(changed));
        Factory.Emails.Sent.Should().Contain(e => e.Kind == FakeEmailSender.Confirm && e.To == newEmail);
    }
}

