using System.Globalization;
using Mediator;
using SSSKL.Application.Features.EventPolls;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Notifications.Commands.SendScheduledNotifications;

internal sealed class SendScheduledNotificationsHandler(
    IEventRepository eventRepository,
    IApplicationUserRepository userRepository,
    IRoleRepository roleRepository,
    IUserNotifier userNotifier,
    IPushWarnings pushWarnings,
    IEventPollRepository pollRepository,
    IFeatureSwitches features,
    ISaldoHistoryRepository saldoHistoryRepository,
    IGlobalSettingRepository globalSettingRepository,
    ILogger<SendScheduledNotificationsHandler> logger) : IRequestHandler<SendScheduledNotificationsCommand>
{
    internal static readonly TimeSpan ReminderLeadTime = TimeSpan.FromHours(24);

    public async ValueTask<Unit> Handle(SendScheduledNotificationsCommand request, CancellationToken cancellationToken)
    {
        // Switched-off features send no reminders (they are sent once switched back on, when still due).
        var disabled = await features.GetDisabledAsync(cancellationToken);

        // Independent: a failure in one must not skip the others. Shutting down (cancellation) still stops them all.
        try
        {
            if (!disabled.Contains(AppFeatures.Events))
                await SendEventReminders(request.Now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending event reminders failed");
        }

        try
        {
            if (!disabled.Contains(AppFeatures.EventPolls))
                await SendPollReminders(request.Now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending date poll reminders failed");
        }

        try
        {
            await pushWarnings.RemindNegativeBalancesAsync(request.Now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending negative saldo reminders failed");
        }

        try
        {
            await SendMonthlyStatements(request.Now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Sending monthly statements failed");
        }

        return Unit.Value;
    }

    private async Task SendEventReminders(DateTime now)
    {
        var events = await eventRepository.GetDueForReminder(now, now + ReminderLeadTime);
        foreach (var evt in events)
        {
            // Mark first, so a failure while sending never sends the reminder twice.
            await eventRepository.MarkReminderSent(evt.Id, now);

            var invited = evt.RequiredRoles.Count == 0
                ? await userRepository.GetConsumerIds()
                : await roleRepository.GetUserIdsInRoles(evt.RequiredRoles.Select(r => r.Name!).Where(n => n != null));

            var responses = evt.Responses.ToDictionary(r => r.UserId, r => r.Status, StringComparer.Ordinal);
            var going = responses.Where(r => r.Value == EventResponseStatus.Accepted).Select(r => r.Key).ToList();
            // "Misschien" counts as not decided yet: they get the nudge too.
            var unanswered = invited
                .Where(id => !responses.TryGetValue(id, out var status) || status == EventResponseStatus.Maybe)
                .Distinct(StringComparer.Ordinal).ToList();

            var when = DescribeStart(evt.StartDateTime, now);
            var link = $"/events/{evt.Id}";

            if (going.Count > 0)
            {
                await userNotifier.NotifyManyAsync(going, $"Herinnering: {evt.Title}",
                    $"{evt.Title} begint {when}.", link, sendPush: true, type: NotificationType.EventReminders);
            }
            if (unanswered.Count > 0)
            {
                await userNotifier.NotifyManyAsync(unanswered, $"Herinnering: {evt.Title}",
                    $"{evt.Title} begint {when}. Ga je ook? Laat het even weten.", link, sendPush: true, type: NotificationType.EventReminders);
            }
        }
    }

    /// <summary>A day before an open poll's deadline: everyone who may answer and hasn't yet.</summary>
    private async Task SendPollReminders(DateTime now)
    {
        var polls = await pollRepository.GetDueForReminder(now, now + ReminderLeadTime);
        foreach (var poll in polls)
        {
            // Mark first, so a failure while sending never sends the reminder twice.
            await pollRepository.MarkReminderSent(poll.Id, now);

            var answered = poll.Options.SelectMany(o => o.Votes).Select(v => v.UserId).ToHashSet(StringComparer.Ordinal);
            var unanswered = (await EventPollAccess.GetInvitedUserIds(poll, userRepository, roleRepository))
                .Where(id => !answered.Contains(id))
                .ToList();
            if (unanswered.Count == 0)
                continue;

            await userNotifier.NotifyManyAsync(unanswered, $"Herinnering: {poll.Title}",
                $"De datumpeiling sluit {DescribeStart(poll.Deadline!.Value, now)}. Geef je beschikbaarheid nog even door.",
                EventPollAccess.Link(poll.Id), sendPush: true, type: NotificationType.EventPolls);
        }
    }

    /// <summary>The first days of the month send the statement from this hour (club time) on, not at night.</summary>
    internal const int StatementHour = 9;

    /// <summary>A month's statement goes out on its 1st to 3rd only, so a late start never sends an old one.</summary>
    internal const int StatementLastDay = 3;

    /// <summary>
    /// From 09:00 on the 1st (club time), once a month: every member who had saldo changes last month gets what they
    /// spent, topped up and transferred, and their saldo now (<see cref="NotificationType.MonthlyStatement"/>).
    /// </summary>
    private async Task SendMonthlyStatements(DateTime now)
    {
        var local = DutchTime.ToLocal(now);
        if (local.Day > StatementLastDay || (local.Day == 1 && local.Hour < StatementHour))
            return;

        var month = new DateOnly(local.Year, local.Month, 1).AddMonths(-1);
        var key = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var sent = await globalSettingRepository.GetByKey(GlobalSettingsKeys.MonthlyStatementSentFor);
        if (string.Equals(sent?.Value, key, StringComparison.Ordinal))
            return;

        // Mark first, so a failure while sending never sends the statement twice.
        await globalSettingRepository.Upsert(GlobalSettingsKeys.MonthlyStatementSentFor, key);

        var consumers = (await userRepository.GetConsumerIds()).ToHashSet(StringComparer.Ordinal);
        var totals = await saldoHistoryRepository.GetTotals(DutchTime.StartOfDayUtc(month), DutchTime.StartOfDayUtc(month.AddMonths(1)));
        var monthName = month.ToString("MMMM", DutchTime.Culture);
        foreach (var total in totals.Where(t => consumers.Contains(t.UserId)))
        {
            await userNotifier.NotifyAsync(total.UserId, $"Je overzicht van {monthName}", DescribeStatement(total),
                "/orders/saldo", sendPush: true, type: NotificationType.MonthlyStatement);
        }
    }

    /// <summary>"8 dingen besteld voor € 12,50 · € 20,00 opgewaardeerd · Je saldo is nu € 7,50."</summary>
    internal static string DescribeStatement(SaldoPeriodTotals total)
    {
        var parts = new List<string>();
        if (total.Items > 0)
            parts.Add($"{total.Items} {(total.Items == 1 ? "ding" : "dingen")} besteld voor {Money(total.Spent)}");
        if (total.ToppedUp > 0)
            parts.Add($"{Money(total.ToppedUp)} opgewaardeerd");
        if (total.Charged > 0)
            parts.Add($"{Money(total.Charged)} in rekening gebracht");
        if (total.Received > 0)
            parts.Add($"{Money(total.Received)} ontvangen");
        if (total.Sent > 0)
            parts.Add($"{Money(total.Sent)} overgemaakt");
        if (total.Refunded > 0)
            parts.Add($"{Money(total.Refunded)} terugbetaald");
        var summary = parts.Count > 0 ? string.Join(" · ", parts) + ". " : "";
        return $"{summary}Je saldo is nu {Money(total.Saldo)}.";
    }

    private static string Money(decimal amount) => amount.ToString("C2", Dutch);

    /// <summary>"vandaag om 20:00" or "morgen om 20:00", in Dutch time.</summary>
    internal static string DescribeStart(DateTime startUtc, DateTime nowUtc) => DutchTime.DescribeStart(startUtc, nowUtc);

    private static readonly CultureInfo Dutch = DutchTime.Culture;
}
