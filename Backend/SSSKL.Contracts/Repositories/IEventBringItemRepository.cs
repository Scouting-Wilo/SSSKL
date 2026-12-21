using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

/// <summary>An event's "wie neemt wat mee" list.</summary>
public interface IEventBringItemRepository
{
    /// <summary>The event's items in the order they were added, with who claimed them.</summary>
    Task<IList<EventBringItem>> GetForEvent(Guid eventId);

    Task<EventBringItem?> GetById(Guid id);

    Task Add(EventBringItem item);

    Task Delete(Guid id);

    /// <summary>Claims the item for the user when nobody has; false when someone else got it first.</summary>
    Task<bool> TryClaim(Guid id, string userId, DateTime claimedOn);

    /// <summary>Frees the item; with <paramref name="onlyFor"/> only when that user holds it.</summary>
    Task<bool> Unclaim(Guid id, string? onlyFor);
}
