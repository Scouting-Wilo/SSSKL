using SSSKL.Domain.Entities;


namespace SSSKL.Contracts.Repositories;

public interface IEventRepository
{
    Task<IList<Event>> GetAll(int skip = 0, int take = 15, bool futureOnly = false, IList<string>? userRoles = null, bool isAdmin = false, string? requiredRole = null);
    Task<int> GetCount(bool futureOnly = false, IList<string>? userRoles = null, bool isAdmin = false, string? requiredRole = null);
    Task<Event?> GetById(Guid id);
    Task Add(Event entity);
    Task Update(Event entity);
    Task UpdateImage(Guid eventId, EventImage image);
    Task Delete(Guid id);
    Task<EventResponse?> GetResponse(Guid eventId, string userId);
    Task AddResponse(EventResponse response);
    Task UpdateResponse(EventResponse response);
    Task DeleteResponse(EventResponse response);
    /// <summary>Events starting in [from, to) whose reminder hasn't been sent, with their responses and required roles.</summary>
    Task<IList<Event>> GetDueForReminder(DateTime from, DateTime to);
    Task MarkReminderSent(Guid eventId, DateTime sentOn);
}
