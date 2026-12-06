using SSSKL.Domain.Entities;

namespace SSSKL.Application.Shared;

/// <summary>
/// Stores in-app notifications for users and optionally sends them as push (web push and the mobile app).
/// Push skips users who turned it off for the <see cref="NotificationType"/>; <see cref="NotificationType.General"/> always pushes.
/// </summary>
public interface IUserNotifier
{
    Task NotifyAsync(string userId, string title, string message, string? linkUri = null, bool sendPush = false,
        NotificationType type = NotificationType.General);

    /// <summary>Notifies the given users, or every user when <paramref name="userIds"/> is null.</summary>
    Task NotifyManyAsync(IEnumerable<string>? userIds, string title, string message, string? linkUri = null, bool sendPush = false,
        NotificationType type = NotificationType.General);
}
