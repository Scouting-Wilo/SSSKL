using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IEventPhotoRepository
{
    /// <summary>The event's photos with their uploader, oldest first.</summary>
    Task<IList<EventPhoto>> GetForEvent(Guid eventId);

    Task<EventPhoto?> GetById(Guid id);

    Task<int> CountForEvent(Guid eventId);

    Task Add(EventPhoto photo);

    /// <summary>Removes the row; the caller deletes its blobs.</summary>
    Task Delete(Guid id);

    /// <summary>Photos added before this moment (UTC), for the retention cleanup.</summary>
    Task<IList<EventPhoto>> GetCreatedBefore(DateTime before);
}
