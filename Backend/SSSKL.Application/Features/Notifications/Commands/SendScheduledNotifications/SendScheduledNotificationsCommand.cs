using Mediator;

namespace SSSKL.Application.Features.Notifications.Commands.SendScheduledNotifications;

/// <summary>
/// The timed pushes: event reminders a day ahead, date poll reminders a day before the deadline and the weekly negative-saldo reminder. Run every few minutes
/// (ScheduledNotificationsService in the API); each reminder is sent once.
/// </summary>
public sealed record SendScheduledNotificationsCommand(DateTime Now) : IRequest;
