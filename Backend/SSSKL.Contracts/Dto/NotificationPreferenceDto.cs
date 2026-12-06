using System.ComponentModel.DataAnnotations;
using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Dto;

/// <summary>Whether the user gets push messages (web push and the app) of one type.</summary>
public class NotificationPreferenceDto
{
    [Required]
    public NotificationType Type { get; set; }

    public bool PushEnabled { get; set; } = true;
}
