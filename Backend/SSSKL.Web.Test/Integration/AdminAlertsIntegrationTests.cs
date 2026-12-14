using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;
using SSSKL.Web.Test.Integration.Infrastructure.Fakes;

namespace SSSKL.Web.Test.Integration;

/// <summary>Sensitive admin changes alert every admin: an in-app notification, a push and an email.</summary>
[TestClass]
public class AdminAlertsIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private Task<List<Notification>> NotificationsFor(string userId, string title) =>
        WithDbAsync(db => Task.FromResult(db.Notification.Where(n => n.UserId == userId && n.Title == title).ToList()));

    [TestMethod]
    public async Task GrantingTheAdminRole_AlertsEveryAdmin_IncludingTheActor()
    {
        var (admin, adminUser) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var otherAdmin = await CreateUserAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User);

        var response = await admin.PutAsJsonAsync($"/api/v1/applicationuser/{member.Id}",
            new { roles = new[] { Roles.User, Roles.Admin }, emailConfirmed = true, phoneNumberConfirmed = false }, CT);
        response.IsSuccessStatusCode.Should().BeTrue(await Describe(response));

        var expected = $"{adminUser.UserName} heeft {member.UserName} beheerder gemaakt.";
        foreach (var recipient in new[] { adminUser, otherAdmin })
        {
            var notifications = await NotificationsFor(recipient.Id, "Nieuwe beheerder");
            notifications.Should().ContainSingle(n => n.Message == expected && n.LinkUri == "/admin/audit");
            Factory.Push.Sent.Should().Contain(p => p.UserId == recipient.Id && p.Message == expected);
            Factory.Emails.Sent.Should().Contain(e => e.Kind == FakeEmailSender.AdminAlert && e.To == recipient.Email && e.Content.Contains(expected));
        }

        // The alert goes out after the change, so the new admin hears about it too.
        (await NotificationsFor(member.Id, "Nieuwe beheerder")).Should().ContainSingle(n => n.Message == expected);
    }

    [TestMethod]
    public async Task LargeTopUp_AlertsAdmins_SmallOneDoesNot()
    {
        var (admin, adminUser) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User);

        var small = await admin.PostAsJsonAsync("/api/v1/topup", new { userName = member.UserName, saldo = 20m }, CT);
        small.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(small));
        var large = await admin.PostAsJsonAsync("/api/v1/topup", new { userName = member.UserName, saldo = 150m }, CT);
        large.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(large));

        var notifications = (await NotificationsFor(adminUser.Id, "Grote opwaardering"))
            .Where(n => n.Message.Contains(member.UserName!)).ToList();
        notifications.Should().ContainSingle().Which.Message.Should().Contain("150,00");
    }

    [TestMethod]
    public async Task MemberDeletingThemselves_AlertsAdmins()
    {
        var (_, adminUser) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var (memberClient, member) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await memberClient.DeleteAsync("/api/v1/applicationuser/me", CT);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));

        (await NotificationsFor(adminUser.Id, "Account verwijderd"))
            .Should().Contain(n => n.Message == $"{member.UserName} heeft het eigen account verwijderd.");
    }

    [TestMethod]
    public async Task AdminTurningOffTwoFactor_AlertsAdmins_AMemberDoesNot()
    {
        var (_, watcher) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var admin = await CreateUserAsync(Roles.Admin);
        var member = await CreateUserAsync(Roles.User);

        foreach (var user in new[] { admin, member })
        {
            var client = await LoginAsync(user);
            string recoveryCode;
            await using (var scope = Factory.Services.CreateAsyncScope())
            {
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var stored = (await userManager.FindByIdAsync(user.Id))!;
                await userManager.SetTwoFactorEnabledAsync(stored, true);
                recoveryCode = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(stored, 1))!.Single();
            }

            var response = await client.PostAsJsonAsync("/api/v1/identity/manage/2fa", new { enable = false, password = Password, twoFactorCode = recoveryCode }, CT);
            response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        }

        var alerts = await NotificationsFor(watcher.Id, "Tweestapsverificatie uitgezet");
        alerts.Should().ContainSingle(n => n.Message == $"Beheerder {admin.UserName} heeft tweestapsverificatie uitgezet.");
        alerts.Should().NotContain(n => n.Message.Contains(member.UserName!));
    }
}
