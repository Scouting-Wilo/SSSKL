namespace SSSKL.Domain.Entities;

/// <summary>A user's choice for one <see cref="NotificationType"/>. No row means push is on.</summary>
public class NotificationPreference : BaseModel
{
    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = default!;

    public NotificationType Type { get; set; }

    public bool PushEnabled { get; set; } = true;
}
