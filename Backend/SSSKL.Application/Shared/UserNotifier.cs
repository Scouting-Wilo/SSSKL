using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Shared;

internal sealed class UserNotifier(
    INotificationRepository notificationRepository,
    IApplicationUserRepository applicationUserRepository,
    INotificationPreferenceRepository preferenceRepository,
    IPushDispatcher pushDispatcher) : IUserNotifier
{
    public Task NotifyAsync(string userId, string title, string message, string? linkUri = null, bool sendPush = false,
        NotificationType type = NotificationType.General)
        => NotifyManyAsync([userId], title, message, linkUri, sendPush, type);

    public async Task NotifyManyAsync(IEnumerable<string>? userIds, string title, string message, string? linkUri = null, bool sendPush = false,
        NotificationType type = NotificationType.General)
    {
        var targetUserIds = (userIds ?? await applicationUserRepository.GetAllIds()).ToList();
        if (targetUserIds.Count == 0) return;

        var notifications = targetUserIds.Select(userId => new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            LinkUri = linkUri,
            IsRead = false,
            CreatedOn = DateTime.UtcNow
        }).ToList();

        await notificationRepository.AddRange(notifications);

        if (!sendPush) return;

        var optedOut = type == NotificationType.General
            ? new HashSet<string>()
            : await preferenceRepository.GetUserIdsWithPushDisabled(type, targetUserIds);

        var pushUserIds = targetUserIds.Where(id => !optedOut.Contains(id)).ToList();
        if (pushUserIds.Count > 0)
        {
            await pushDispatcher.DispatchAsync(pushUserIds, title, message, linkUri);
        }
    }
}
