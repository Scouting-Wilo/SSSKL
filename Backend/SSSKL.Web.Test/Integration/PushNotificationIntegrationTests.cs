using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SSSKL.Application.Features.Notifications.Commands.SendScheduledNotifications;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>App push tokens, notification preferences, low saldo/stock warnings and the scheduled reminders.</summary>
[TestClass]
public class PushNotificationIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static object Order(Guid productId, string userId) =>
        new { products = new[] { productId }, users = new[] { Guid.Parse(userId) }, amount = 1, split = false };

    private async Task SendScheduledAsync(DateTime now)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(new SendScheduledNotificationsCommand(now), CT);
    }

    [TestMethod]
    public async Task RegisterDevice_StoresToken_AndUnregisterRemovesIt()
    {
        var (client, user) = await CreateAuthenticatedClientAsync();
        var token = $"fcm-{Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync("/api/v1/notifications/devices", new { token, platform = "Android" }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));
        (await WithDbAsync(db => db.DevicePushToken.AsNoTracking().SingleAsync(t => t.Token == token, CT)))
            .Should().Match<DevicePushToken>(t => t.UserId == user.Id && t.Platform == DevicePlatform.Android);

        response = await client.PostAsJsonAsync("/api/v1/notifications/devices/unregister", new { token }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await WithDbAsync(db => db.DevicePushToken.AnyAsync(t => t.Token == token, CT))).Should().BeFalse();
    }

    [TestMethod]
    public async Task RegisterDevice_SameTokenOtherUser_MovesToken()
    {
        var (first, _) = await CreateAuthenticatedClientAsync();
        var (second, secondUser) = await CreateAuthenticatedClientAsync();
        var token = $"apns-{Guid.NewGuid():N}";

        (await first.PostAsJsonAsync("/api/v1/notifications/devices", new { token, platform = "Ios" }, CT)).EnsureSuccessStatusCode();
        (await second.PostAsJsonAsync("/api/v1/notifications/devices", new { token, platform = "ios" }, CT)).EnsureSuccessStatusCode();

        var stored = await WithDbAsync(db => db.DevicePushToken.AsNoTracking().Where(t => t.Token == token).ToListAsync(CT));
        stored.Should().ContainSingle().Which.UserId.Should().Be(secondUser.Id);
    }

    [TestMethod]
    public async Task RegisterDevice_UnknownPlatform_Returns400()
    {
        var (client, _) = await CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/notifications/devices", new { token = "abc", platform = "Windows" }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Preferences_DefaultOn_LowStockOnlyForAdmins()
    {
        var (user, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        var userPrefs = await ReadJsonAsync<JsonElement>(await user.GetAsync("/api/v1/notifications/preferences", CT));
        var adminPrefs = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/notifications/preferences", CT));

        userPrefs.EnumerateArray().Should().OnlyContain(p => p.GetProperty("pushEnabled").GetBoolean());
        userPrefs.EnumerateArray().Select(p => p.GetProperty("type").GetString()).Should().NotContain("LowStock").And.Contain("LowBalance");
        adminPrefs.EnumerateArray().Select(p => p.GetProperty("type").GetString()).Should().Contain("LowStock");
    }

    [TestMethod]
    public async Task Preferences_Update_IsStored_AndLowStockRefusedForUsers()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await client.PutAsJsonAsync("/api/v1/notifications/preferences", new[] { new { type = "Quotes", pushEnabled = false } }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var prefs = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/notifications/preferences", CT));
        prefs.EnumerateArray().Single(p => p.GetProperty("type").GetString() == "Quotes").GetProperty("pushEnabled").GetBoolean().Should().BeFalse();

        response = await client.PutAsJsonAsync("/api/v1/notifications/preferences", new[] { new { type = "LowStock", pushEnabled = false } }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task Order_BelowThreshold_PushesLowSaldo_UnlessTurnedOff()
    {
        await SeedGlobalSettingAsync(GlobalSettingsKeys.LowBalanceThreshold, "5");
        var product = await SeedProductAsync(price: 2m, stock: 100);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 6m);
        var (optedOutClient, optedOut) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 6m);
        (await optedOutClient.PutAsJsonAsync("/api/v1/notifications/preferences", new[] { new { type = "LowBalance", pushEnabled = false } }, CT))
            .EnsureSuccessStatusCode();

        (await client.PostAsJsonAsync("/api/v1/order", Order(product.Id, user.Id), CT)).EnsureSuccessStatusCode();
        (await optedOutClient.PostAsJsonAsync("/api/v1/order", Order(product.Id, optedOut.Id), CT)).EnsureSuccessStatusCode();
        // Already below: no second warning.
        (await client.PostAsJsonAsync("/api/v1/order", Order(product.Id, user.Id), CT)).EnsureSuccessStatusCode();

        Factory.Push.Sent.Where(p => p.UserId == user.Id && p.Title == "Je saldo is laag").Should().ContainSingle();
        Factory.NativePush.Sent.Where(p => p.UserId == user.Id && p.Title == "Je saldo is laag").Should().ContainSingle()
            .Which.Url.Should().Be("/orders/saldo?opwaarderen=1");
        Factory.NativePush.Sent.Should().NotContain(p => p.UserId == optedOut.Id);
        // The in-app notification is still there.
        (await WithDbAsync(db => db.Notification.CountAsync(n => n.UserId == optedOut.Id && n.Title == "Je saldo is laag", CT))).Should().Be(1);
    }

    [TestMethod]
    public async Task Order_StockReachesThreshold_PushesAdmins()
    {
        await SeedGlobalSettingAsync(GlobalSettingsKeys.LowStockThreshold, "3");
        var admin = await CreateUserAsync(Roles.Admin);
        var product = await SeedProductAsync(price: 1m, stock: 4);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 50m);

        (await client.PostAsJsonAsync("/api/v1/order", Order(product.Id, user.Id), CT)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/v1/order", Order(product.Id, user.Id), CT)).EnsureSuccessStatusCode();

        Factory.NativePush.Sent.Where(p => p.UserId == admin.Id && p.Message.Contains(product.Name)).Should().ContainSingle()
            .Which.Url.Should().Be("/admin/products");
        Factory.NativePush.Sent.Should().NotContain(p => p.UserId == user.Id && p.Message.Contains(product.Name));
    }

    [TestMethod]
    public async Task Scheduled_RemindsGoingAndUnansweredOnce()
    {
        var role = await CreateRoleAsync();
        var creator = await CreateUserAsync(Roles.User);
        var going = await CreateUserAsync(Roles.User);
        var declined = await CreateUserAsync(Roles.User);
        var unanswered = await CreateUserAsync(Roles.User);
        var outsider = await CreateUserAsync(Roles.User);
        foreach (var u in new[] { creator, going, declined, unanswered }) await AddToRoleAsync(u, role);

        var now = DateTime.UtcNow;
        var evt = await WithDbAsync(async db =>
        {
            var e = new Event
            {
                Title = $"Kamp {Guid.NewGuid():N}"[..12],
                Description = "x",
                StartDateTime = now.AddHours(20),
                EndDateTime = now.AddHours(30),
                CreatorId = creator.Id,
                RequiredRoles = [await db.Roles.SingleAsync(r => r.Name == role, CT)],
            };
            e.Responses.Add(new EventResponse { EventId = e.Id, UserId = going.Id, Status = EventResponseStatus.Accepted });
            e.Responses.Add(new EventResponse { EventId = e.Id, UserId = declined.Id, Status = EventResponseStatus.Declined });
            db.Event.Add(e);
            await db.SaveChangesAsync(CT);
            return e;
        });

        await SendScheduledAsync(now);
        await SendScheduledAsync(now.AddMinutes(10));

        var reminders = Factory.NativePush.Sent.Where(p => p.Url == $"/events/{evt.Id}").ToList();
        reminders.Select(p => p.UserId).Should().BeEquivalentTo([going.Id, unanswered.Id, creator.Id]);
        reminders.Single(p => p.UserId == unanswered.Id).Message.Should().Contain("Ga je ook?");
        reminders.Should().NotContain(p => p.UserId == declined.Id || p.UserId == outsider.Id);
    }

    [TestMethod]
    public async Task Scheduled_NegativeSaldo_RemindsWeekly()
    {
        var user = await CreateUserAsync(Roles.User, saldo: -3m);
        var now = DateTime.UtcNow;

        await SendScheduledAsync(now);
        await SendScheduledAsync(now.AddDays(1));
        Factory.NativePush.Sent.Count(p => p.UserId == user.Id && p.Title == "Je saldo is negatief").Should().Be(1);

        await SendScheduledAsync(now.AddDays(8));
        Factory.NativePush.Sent.Count(p => p.UserId == user.Id && p.Title == "Je saldo is negatief").Should().Be(2);
    }
}
