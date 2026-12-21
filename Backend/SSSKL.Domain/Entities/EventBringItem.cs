using System.ComponentModel.DataAnnotations;

namespace SSSKL.Domain.Entities;

/// <summary>"Wie neemt wat mee": something the organisers want brought to an event; one member claims it.</summary>
public class EventBringItem : BaseModel
{
    public const int MaxNameLength = 100;

    [Required]
    public Guid EventId { get; set; }

    public Event Event { get; set; } = default!;

    [Required]
    [MaxLength(MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Who brings it; null: still open.</summary>
    public string? ClaimedById { get; set; }

    public ApplicationUser? ClaimedBy { get; set; }

    public DateTime? ClaimedOn { get; set; }
}
