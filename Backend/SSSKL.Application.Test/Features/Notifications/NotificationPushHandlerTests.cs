using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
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
            Substitute.For<IUserNotifier>(), warnings, Substitute.For<IEventPollRepository>(), new TestFeatureSwitches(), Substitute.For<ISaldoHistoryRepository>(), Substitute.For<IGlobalSettingRepository>(), NullLogger<SendScheduledNotificationsHandler>.Instance);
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
            Substitute.For<ISaldoHistoryRepository>(), Substitute.For<IGlobalSettingRepository>(), NullLogger<SendScheduledNotificationsHandler>.Instance);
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
            Substitute.For<IPushWarnings>(), Substitute.For<IEventPollRepository>(), new TestFeatureSwitches(), Substitute.For<ISaldoHistoryRepository>(), Substitute.For<IGlobalSettingRepository>(), NullLogger<SendScheduledNotificationsHandler>.Instance);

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

    private static SendScheduledNotificationsHandler StatementSut(IApplicationUserRepository users, IUserNotifier notifier,
        ISaldoHistoryRepository history, IGlobalSettingRepository settings) =>
        new(Substitute.For<IEventRepository>(), users, Substitute.For<IRoleRepository>(), notifier, Substitute.For<IPushWarnings>(),
            Substitute.For<IEventPollRepository>(), new TestFeatureSwitches(), history, settings, NullLogger<SendScheduledNotificationsHandler>.Instance);

    [TestMethod]
    public async Task Scheduled_MonthlyStatement_OnTheFirstAfterNine_SendsLastMonthOnce()
    {
        // 1 December 2026, 09:10 in Amsterdam (UTC+1).
        var now = new DateTime(2026, 12, 1, 8, 10, 0, DateTimeKind.Utc);
        var users = Substitute.For<IApplicationUserRepository>();
        users.GetConsumerIds().Returns(["anna", "bert"]);
        var notifier = Substitute.For<IUserNotifier>();
        var history = Substitute.For<ISaldoHistoryRepository>();
        history.GetTotals(new DateTime(2026, 10, 31, 23, 0, 0), new DateTime(2026, 11, 30, 23, 0, 0)).Returns(
        [
            new SaldoPeriodTotals("anna", 8, 12.5m, 20m, 0m, 0m, 0m, 0m, 7.5m),
            new SaldoPeriodTotals("kiosk", 3, 3m, 0m, 0m, 0m, 0m, 0m, 0m)
        ]);
        var settings = Substitute.For<IGlobalSettingRepository>();

        await StatementSut(users, notifier, history, settings).Handle(new SendScheduledNotificationsCommand(now), CancellationToken.None);

        await settings.Received(1).Upsert(GlobalSettingsKeys.MonthlyStatementSentFor, "2026-11");
        await notifier.Received(1).NotifyAsync("anna", "Je overzicht van november", Arg.Is<string>(m => m.Contains("8 dingen besteld") && m.EndsWith("Je saldo is nu € 7,50.")),
            "/orders/saldo", true, NotificationType.MonthlyStatement);
        await notifier.DidNotReceive().NotifyAsync("kiosk", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<NotificationType>());
    }

    [TestMethod]
    public async Task Scheduled_MonthlyStatement_AlreadySent_TooEarlyOrTooLate_SendsNothing()
    {
        var history = Substitute.For<ISaldoHistoryRepository>();
        var settings = Substitute.For<IGlobalSettingRepository>();
        settings.GetByKey(GlobalSettingsKeys.MonthlyStatementSentFor).Returns(new GlobalSetting { Key = GlobalSettingsKeys.MonthlyStatementSentFor, Value = "2026-11" });
        var sut = StatementSut(Substitute.For<IApplicationUserRepository>(), Substitute.For<IUserNotifier>(), history, settings);

        await sut.Handle(new SendScheduledNotificationsCommand(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc)), CancellationToken.None);
        settings.GetByKey(GlobalSettingsKeys.MonthlyStatementSentFor).ReturnsNull();
        await sut.Handle(new SendScheduledNotificationsCommand(new DateTime(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc)), CancellationToken.None);
        await sut.Handle(new SendScheduledNotificationsCommand(new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc)), CancellationToken.None);

        await history.DidNotReceiveWithAnyArgs().GetTotals(default, default);
        await settings.DidNotReceiveWithAnyArgs().Upsert(default!, default!);
    }

    [TestMethod]
    public void DescribeStatement_ListsOnlyWhatHappened()
    {
        SendScheduledNotificationsHandler.DescribeStatement(new SaldoPeriodTotals("a", 1, 1.5m, 0m, 5m, 2m, 3m, 1.5m, -4m))
            .Should().Be("1 ding besteld voor € 1,50 · € 5,00 in rekening gebracht · € 2,00 ontvangen · € 3,00 overgemaakt · € 1,50 terugbetaald. Je saldo is nu € -4,00.");
        SendScheduledNotificationsHandler.DescribeStatement(new SaldoPeriodTotals("a", 0, 0m, 10m, 0m, 0m, 0m, 0m, 10m))
            .Should().Be("€ 10,00 opgewaardeerd. Je saldo is nu € 10,00.");
    }
}
