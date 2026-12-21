using System.Globalization;
using Mediator;
using SSSKL.Application.Features.EventPolls;
using SSSKL.Application.Shared;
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

    /// <summary>"vandaag om 20:00" or "morgen om 20:00", in Dutch time.</summary>
    internal static string DescribeStart(DateTime startUtc, DateTime nowUtc)
    {
        var zone = DutchTimeZone.Value;
        var start = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc), zone);
        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), zone).Date;
        var day = start.Date == today ? "vandaag" : start.Date == today.AddDays(1) ? "morgen" : start.ToString("dddd d MMMM", Dutch);
        return $"{day} om {start:HH:mm}";
    }

    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

    private static readonly Lazy<TimeZoneInfo> DutchTimeZone = new(() =>
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        }
    });
}
