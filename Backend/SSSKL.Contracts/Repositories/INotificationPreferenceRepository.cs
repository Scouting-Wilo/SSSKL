using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface INotificationPreferenceRepository
{
    /// <summary>The user's stored choices; a type without one has push on.</summary>
    Task<IList<NotificationPreference>> GetForUser(string userId);

    /// <summary>Stores the choices, replacing earlier ones for the same types.</summary>
    Task Set(string userId, IReadOnlyDictionary<NotificationType, bool> pushEnabled);

    /// <summary>Of <paramref name="userIds"/>, those who turned push off for the type.</summary>
    Task<ISet<string>> GetUserIdsWithPushDisabled(NotificationType type, IEnumerable<string> userIds);
}
