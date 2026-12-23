using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events;

/// <summary>
/// Who hears about an event: a new one notifies everyone who may join it (<see cref="NotificationType.NewEvents"/>),
/// a moved, re-placed or called-off one those who said yes or maybe (<see cref="NotificationType.EventReminders"/>).
/// Best effort: the change itself has been saved, so a failure is only logged.
/// </summary>
internal static class EventNotifications
{
    public static string Link(Guid eventId) => $"/events/{eventId}";

    /// <summary>Everyone the event is for: all members, or the members of its roles (like the reminders).</summary>
    public static async Task<IList<string>> InvitedUserIds(Event e, IApplicationUserRepository userRepository, IRoleRepository roleRepository)
    {
        var ids = e.RequiredRoles.Count == 0
            ? await userRepository.GetConsumerIds()
            : await roleRepository.GetUserIdsInRoles(e.RequiredRoles.Select(r => r.Name!).Where(n => n != null));
        return ids.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Those who said yes or maybe, without the member who made the change.</summary>
    public static IList<string> Interested(Event e, string exceptUserId) =>
        e.Responses
            .Where(r => r.Status is EventResponseStatus.Accepted or EventResponseStatus.Maybe && r.UserId != exceptUserId)
            .Select(r => r.UserId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    public static async Task NotifyNewAsync(Event e, int count, string creatorId, IApplicationUserRepository userRepository,
        IRoleRepository roleRepository, IUserNotifier userNotifier, DateTime nowUtc)
    {
        var invited = (await InvitedUserIds(e, userRepository, roleRepository)).Where(id => id != creatorId).ToList();
        if (invited.Count == 0)
            return;

        var when = DutchTime.DescribeStart(e.StartDateTime, nowUtc);
        var message = count > 1 ? $"{Capitalize(when)}, en daarna nog {count - 1} keer. Ga je mee?" : $"{Capitalize(when)}. Ga je mee?";
        await userNotifier.NotifyManyAsync(invited, $"Nieuw evenement: {e.Title}", message, Link(e.Id),
            sendPush: true, type: NotificationType.NewEvents);
    }

    /// <summary>The start moved or the place changed: tells those coming what it is now.</summary>
    public static async Task NotifyChangedAsync(Event e, string changedBy, IUserNotifier userNotifier, DateTime nowUtc)
    {
        var interested = Interested(e, changedBy);
        if (interested.Count == 0)
            return;

        var place = string.IsNullOrWhiteSpace(e.LocationName) ? "" : $" in {e.LocationName.Trim()}";
        await userNotifier.NotifyManyAsync(interested, $"Gewijzigd: {e.Title}",
            $"{e.Title} is nu {DutchTime.DescribeStart(e.StartDateTime, nowUtc)}{place}.", Link(e.Id),
            sendPush: true, type: NotificationType.EventReminders);
    }

    public static async Task NotifyCancelledAsync(Event e, string cancelledBy, IUserNotifier userNotifier, DateTime nowUtc)
    {
        var interested = Interested(e, cancelledBy);
        if (interested.Count == 0)
            return;

        await userNotifier.NotifyManyAsync(interested, $"Afgelast: {e.Title}",
            $"{e.Title} van {DutchTime.DescribeStart(e.StartDateTime, nowUtc)} gaat niet door.", "/events",
            sendPush: true, type: NotificationType.EventReminders);
    }

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpper(text[0], DutchTime.Culture) + text[1..];
}
