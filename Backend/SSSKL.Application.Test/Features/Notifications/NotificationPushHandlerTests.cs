using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Application.Features.Notifications.Commands.RegisterDevice;
using SSSKL.Application.Features.Notifications.Commands.SendScheduledNotifications;
using SSSKL.Application.Features.Notifications.Commands.UpdateNotificationPreferences;
using SSSKL.Application.Features.Notifications.Queries.GetNotificationPreferences;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Application.Test.Util;

namespace SSSKL.Application.Test.Features.Notifications;

[TestClass]
public class NotificationPushHandlerTests
{
    private INotificationPreferenceRepository _preferences = null!;
    private IUserRoleProvider _roles = null!;

    [TestInitialize]
    public void Init()
    {
        _preferences = Substitute.For<INotificationPreferenceRepository>();
        _roles = Substitute.For<IUserRoleProvider>();
        _roles.GetRoles("user").Returns([Roles.User]);
        _roles.GetRoles("admin").Returns([Roles.Admin]);
    }

    [TestMethod]
    public async Task RegisterDevice_ParsesPlatform_AndRejectsUnknownOnes()
    {
        var tokens = Substitute.For<IDevicePushTokenRepository>();
        var sut = new RegisterDeviceHandler(tokens);

        await sut.Handle(new RegisterDeviceCommand("u", new DevicePushTokenDto { Token = " tok ", Platform = "ios" }), CancellationToken.None);
        await tokens.Received(1).Upsert("u", "tok", DevicePlatform.Ios);

        await sut.Invoking(s => s.Handle(new RegisterDeviceCommand("u", new DevicePushTokenDto { Token = "t", Platform = "7" }), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
        await sut.Invoking(s => s.Handle(new RegisterDeviceCommand("u", new DevicePushTokenDto { Token = " ", Platform = "Android" }), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task GetPreferences_FillsMissingWithOn_AndAddsLowStockForAdmins()
    {
        _preferences.GetForUser("user").Returns([new NotificationPreference { Type = NotificationType.Quotes, PushEnabled = false }]);
        var sut = new GetNotificationPreferencesHandler(_preferences, _roles);

        var user = await sut.Handle(new GetNotificationPreferencesQuery("user"), CancellationToken.None);
        var admin = await sut.Handle(new GetNotificationPreferencesQuery("admin"), CancellationToken.None);

        user.Single(p => p.Type == NotificationType.Quotes).PushEnabled.Should().BeFalse();
        user.Where(p => p.Type != NotificationType.Quotes).Should().OnlyContain(p => p.PushEnabled);
        user.Select(p => p.Type).Should().NotContain([NotificationType.LowStock, NotificationType.General]);
        admin.Select(p => p.Type).Should().Contain(NotificationType.LowStock);
    }

    [TestMethod]
    public async Task UpdatePreferences_StoresChoices_AndRejectsGeneral()
    {
        var sut = new UpdateNotificationPreferencesHandler(_preferences, _roles);

        await sut.Handle(new UpdateNotificationPreferencesCommand("user",
        [
            new NotificationPreferenceDto { Type = NotificationType.Orders, PushEnabled = true },
            new NotificationPreferenceDto { Type = NotificationType.Orders, PushEnabled = false }
        ]), CancellationToken.None);
        await _preferences.Received(1).Set("user", Arg.Is<IReadOnlyDictionary<NotificationType, bool>>(d =>
            d.Count == 1 && !d[NotificationType.Orders]));

        await sut.Invoking(s => s.Handle(new UpdateNotificationPreferencesCommand("user",
                [new NotificationPreferenceDto { Type = NotificationType.General, PushEnabled = false }]), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task Scheduled_EventRemindersFail_StillRemindsNegativeBalances()
    {
        var events = Substitute.For<IEventRepository>();
        events.GetDueForReminder(Arg.Any<DateTime>(), Arg.Any<DateTime>()).ThrowsAsync(new InvalidOperationException("db"));
        var warnings = Substitute.For<IPushWarnings>();
        var sut = new SendScheduledNotificationsHandler(events, Substitute.For<IApplicationUserRepository>(), Substitute.For<IRoleRepository>(),
            Substitute.For<IUserNotifier>(), warnings, Substitute.For<IEventPollRepository>(), new TestFeatureSwitches(), NullLogger<SendScheduledNotificationsHandler>.Instance);
        var now = DateTime.UtcNow;

        await sut.Handle(new SendScheduledNotificationsCommand(now), CancellationToken.None);

        await warnings.Received(1).RemindNegativeBalancesAsync(now);
    }

    [TestMethod]
    public async Task Scheduled_SwitchedOffEventsAndPolls_SendNoReminders()
    {
        var events = Substitute.For<IEventRepository>();
        var polls = Substitute.For<IEventPollRepository>();
        var warnings = Substitute.For<IPushWarnings>();
        var sut = new SendScheduledNotificationsHandler(events, Substitute.For<IApplicationUserRepository>(), Substitute.For<IRoleRepository>(),
            Substitute.For<IUserNotifier>(), warnings, polls, new TestFeatureSwitches(AppFeatures.Events, AppFeatures.EventPolls),
            NullLogger<SendScheduledNotificationsHandler>.Instance);
        var now = DateTime.UtcNow;

        await sut.Handle(new SendScheduledNotificationsCommand(now), CancellationToken.None);

        await events.DidNotReceiveWithAnyArgs().GetDueForReminder(default, default);
        await polls.DidNotReceiveWithAnyArgs().GetDueForReminder(default, default);
        await warnings.Received(1).RemindNegativeBalancesAsync(now);
    }

    [TestMethod]
    public async Task Scheduled_EventWithoutRoles_InvitesConsumers_AndMarksBeforeSending()
    {
        var now = new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);
        var evt = new Event { Title = "Bonte avond", StartDateTime = now.AddHours(20) };
        evt.Responses.Add(new EventResponse { UserId = "yes", Status = EventResponseStatus.Accepted });
        evt.Responses.Add(new EventResponse { UserId = "no", Status = EventResponseStatus.Declined });
        var events = Substitute.For<IEventRepository>();
        events.GetDueForReminder(now, now.AddHours(24)).Returns([evt]);
        var users = Substitute.For<IApplicationUserRepository>();
        users.GetConsumerIds().Returns(["yes", "no", "maybe"]);
        var notifier = Substitute.For<IUserNotifier>();
        var sut = new SendScheduledNotificationsHandler(events, users, Substitute.For<IRoleRepository>(), notifier,
            Substitute.For<IPushWarnings>(), Substitute.For<IEventPollRepository>(), new TestFeatureSwitches(), NullLogger<SendScheduledNotificationsHandler>.Instance);

        await sut.Handle(new SendScheduledNotificationsCommand(now), CancellationToken.None);

        await events.Received(1).MarkReminderSent(evt.Id, now);
        await notifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>?>(ids => ids!.Single() == "yes"),
            "Herinnering: Bonte avond", "Bonte avond begint morgen om 15:00.", $"/events/{evt.Id}", true, NotificationType.EventReminders);
        await notifier.Received(1).NotifyManyAsync(Arg.Is<IEnumerable<string>?>(ids => ids!.Single() == "maybe"),
            Arg.Any<string>(), Arg.Is<string>(m => m.Contains("Ga je ook?")), Arg.Any<string>(), true, NotificationType.EventReminders);
    }

    [TestMethod]
    [DataRow("2026-12-01T18:00:00Z", "2026-12-01T19:30:00Z", "vandaag om 20:30")]
    [DataRow("2026-12-01T22:30:00Z", "2026-12-01T23:30:00Z", "morgen om 00:30")]
    [DataRow("2026-07-01T10:00:00Z", "2026-07-02T08:00:00Z", "morgen om 10:00")]
    public void DescribeStart_UsesDutchTime(string now, string start, string expected)
    {
        SendScheduledNotificationsHandler.DescribeStart(
                DateTime.Parse(start, null, System.Globalization.DateTimeStyles.AdjustToUniversal),
                DateTime.Parse(now, null, System.Globalization.DateTimeStyles.AdjustToUniversal))
            .Should().Be(expected);
    }
}
