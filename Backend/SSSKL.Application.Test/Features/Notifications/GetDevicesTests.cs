using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.Notifications.Queries.GetDevices;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Notifications;

[TestClass]
public class GetDevicesTests
{
    [TestMethod]
    [DataRow("https://web.push.apple.com/QGuQyavXutnMH", "Safari")]
    [DataRow("https://updates.push.services.mozilla.com/wpush/v2/abc", "Firefox")]
    [DataRow("https://wns2-db5p.notify.windows.com/w/?token=abc", "Edge")]
    [DataRow("https://fcm.googleapis.com/fcm/send/abc", "Chrome")]
    [DataRow("https://push.example.org/abc", "Browser")]
    [DataRow("not a url", "Browser")]
    public void BrowserOf_NamesTheBrowserByItsPushService(string endpoint, string expected) =>
        GetDevicesHandler.BrowserOf(endpoint).Should().Be(expected);

    [TestMethod]
    public async Task Handle_ListsAppsAndBrowsersMostRecentlySeenFirst()
    {
        var tokens = Substitute.For<IDevicePushTokenRepository>();
        var subscriptions = Substitute.For<IPushSubscriptionRepository>();
        var day = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        tokens.GetForUser("u1").Returns(new List<DevicePushToken>
        {
            new() { Platform = DevicePlatform.Android, CreatedOn = day, UpdatedOn = day.AddDays(5) }
        });
        subscriptions.GetForUser("u1").Returns(new List<PushSubscription>
        {
            new() { Endpoint = "https://web.push.apple.com/x", CreatedOn = day.AddDays(7) }
        });

        var devices = await new GetDevicesHandler(tokens, subscriptions).Handle(new GetDevicesQuery("u1"), CancellationToken.None);

        devices.Select(d => (d.Kind, d.Platform)).Should().Equal(("Browser", "Safari"), ("App", "Android"));
        devices[1].LastSeenOn.Should().Be(day.AddDays(5));
    }
}
