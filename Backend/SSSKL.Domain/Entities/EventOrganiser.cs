namespace SSSKL.Domain.Entities;

/// <summary>
/// A co-organiser of an event. The creator (<see cref="Event.CreatorId"/>) is always an organiser and has no row here.
/// </summary>
public class EventOrganiser
{
    public Guid EventId { get; set; }

    public Event Event { get; set; } = default!;

    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = default!;
}
