using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SSSKL.Application.Features.Maintenance.Commands.ApplyRetention;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Services;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class OnboardingAndRetentionIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private async Task<JsonElement> OnboardingAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/applicationuser/me/onboarding", CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        return await ReadJsonAsync<JsonElement>(response);
    }

    [TestMethod]
    public async Task Onboarding_TicksStepsAndDismissalHolds()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var start = await OnboardingAsync(client);
        start.GetProperty("hasPasskey").GetBoolean().Should().BeFalse();
        start.GetProperty("hasPush").GetBoolean().Should().BeFalse();
        start.GetProperty("hasProfilePicture").GetBoolean().Should().BeFalse();
        start.GetProperty("hasCalendarFeed").GetBoolean().Should().BeFalse();
        start.GetProperty("dismissed").GetBoolean().Should().BeFalse();

        (await client.GetAsync("/api/v1/events/calendar/feed", CT)).EnsureSuccessStatusCode();
        (await client.PostAsync("/api/v1/notifications/devices",
            JsonContent.Create(new { token = $"tok-{Guid.NewGuid():N}", platform = "Android" }), CT)).EnsureSuccessStatusCode();

        var later = await OnboardingAsync(client);
        later.GetProperty("hasCalendarFeed").GetBoolean().Should().BeTrue();
        later.GetProperty("hasPush").GetBoolean().Should().BeTrue();

        var dismiss = await client.PostAsync("/api/v1/applicationuser/me/onboarding/dismiss", null, CT);
        dismiss.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(dismiss));
        (await OnboardingAsync(client)).GetProperty("dismissed").GetBoolean().Should().BeTrue();
    }

    [TestMethod]
    public async Task Onboarding_RequiresSignIn()
    {
        (await AnonymousClient().GetAsync("/api/v1/applicationuser/me/onboarding", CT))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    public async Task Retention_DeletesOldUnconfirmedAccountsAndNotifications_KeepsMembers()
    {
        var now = DateTime.UtcNow;
        var stale = await CreateUserAsync(emailConfirmed: false);
        var fresh = await CreateUserAsync(emailConfirmed: false);
        var member = await CreateUserAsync();
        await WithDbAsync(async db =>
        {
            await db.Users.Where(u => u.Id == stale.Id || u.Id == member.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.CreatedOn, now.AddDays(-30)), CT);
            db.Notification.AddRange(
                new Notification { UserId = member.Id, Title = "oud", Message = "-", CreatedOn = now.AddDays(-200) },
                new Notification { UserId = member.Id, Title = "nieuw", Message = "-", CreatedOn = now.AddDays(-1) });
            return await db.SaveChangesAsync(CT);
        });

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new ApplyRetentionCommand(now), CT);
            result.UnconfirmedAccounts.Should().BeGreaterThanOrEqualTo(1);
        }

        var remaining = await WithDbAsync(db => db.Users.Where(u => u.Id == stale.Id || u.Id == fresh.Id || u.Id == member.Id)
            .Select(u => u.Id).ToListAsync(CT));
        remaining.Should().BeEquivalentTo([fresh.Id, member.Id]);
        var titles = await WithDbAsync(db => db.Notification.Where(n => n.UserId == member.Id).Select(n => n.Title).ToListAsync(CT));
        titles.Should().Equal("nieuw");
        var audit = await WithDbAsync(db => db.AuditEntry.AnyAsync(e => e.Action == AuditActions.MaintenanceRetention, CT));
        audit.Should().BeTrue();
    }

    [TestMethod]
    public void DataRetentionService_RunsNightlyAtThree()
    {
        DataRetentionService.NextRun(new DateTime(2026, 12, 12, 1, 0, 0, DateTimeKind.Utc))
            .Should().Be(new DateTime(2026, 12, 12, 3, 0, 0, DateTimeKind.Utc));
        DataRetentionService.NextRun(new DateTime(2026, 12, 12, 3, 0, 0, DateTimeKind.Utc))
            .Should().Be(new DateTime(2026, 12, 13, 3, 0, 0, DateTimeKind.Utc));
        DataRetentionService.NextRun(new DateTime(2026, 12, 12, 22, 0, 0, DateTimeKind.Utc))
            .Should().Be(new DateTime(2026, 12, 13, 3, 0, 0, DateTimeKind.Utc));
    }
}
