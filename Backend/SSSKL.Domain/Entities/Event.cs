using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace SSSKL.Domain.Entities;

public class Event : BaseModel
{
    [Required]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Description { get; set; } = string.Empty; // Rich text

    public EventImage? Image { get; set; }

    [Required]
    public DateTime StartDateTime { get; set; }

    [Required]
    public DateTime EndDateTime { get; set; }

    [Required]
    public string CreatorId { get; set; } = string.Empty;

    [ForeignKey("CreatorId")]
    public ApplicationUser Creator { get; set; } = default!;

    public string? LocationName { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }
    /// <summary>After this moment (UTC) nobody can respond or change their response; null: no deadline.</summary>
    public DateTime? ResponseDeadline { get; set; }
    /// <summary>The most people that can attend; null: no limit.</summary>
    public int? MaxAttendees { get; set; }

    /// <summary>Co-organisers besides the creator; they can manage the event like the creator, except delete it.</summary>
    public ICollection<EventOrganiser> Organisers { get; set; } = new List<EventOrganiser>();

    public ICollection<EventResponse> Responses { get; set; } = new List<EventResponse>();
    
    /// <summary>When the reminder a day before the event was sent; null while it hasn't been.</summary>
    public DateTime? ReminderSentOn { get; set; }

    public ICollection<IdentityRole> RequiredRoles { get; set; } = new List<IdentityRole>();

    /// <summary>Whether the user is the creator or a co-organiser.</summary>
    public bool IsOrganiser(string userId) =>
        CreatorId == userId || Organisers.Any(o => o.UserId == userId);

    public int AcceptedCount => Responses.Count(r => r.Status == EventResponseStatus.Accepted);

    public bool IsResponseClosed(DateTime utcNow) => ResponseDeadline is { } deadline && utcNow > deadline;

    public bool IsFull => MaxAttendees is { } max && AcceptedCount >= max;
}
