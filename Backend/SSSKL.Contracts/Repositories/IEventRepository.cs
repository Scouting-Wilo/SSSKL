using SSSKL.Domain.Entities;


namespace SSSKL.Contracts.Repositories;

public interface IEventRepository
{
    Task<IList<Event>> GetAll(int skip = 0, int take = 15, bool futureOnly = false, IList<string>? userRoles = null, bool isAdmin = false, string? requiredRole = null);
    Task<int> GetCount(bool futureOnly = false, IList<string>? userRoles = null, bool isAdmin = false, string? requiredRole = null);
    Task<Event?> GetById(Guid id);
    /// <summary>The events that end at or after <paramref name="endsAfter"/> and the user may see, with their responses, by start.</summary>
    /// <summary>
    /// The events the user may see that haven't ended by <paramref name="endsAfter"/> and start before
    /// <paramref name="startsBefore"/>, with everything <c>ToDto</c> needs, by start.
    /// </summary>
    Task<IList<Event>> GetRunningBetween(DateTime endsAfter, DateTime startsBefore, IList<string>? userRoles, bool isAdmin);
    Task<IList<Event>> GetForCalendar(DateTime endsAfter, IList<string>? userRoles, bool isAdmin);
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
    /// <summary>
    /// Events the user may see whose title or place contains <paramref name="term"/> (case-insensitive):
    /// upcoming and running ones first (soonest first), then past ones (latest first). No related data loaded.
    /// </summary>
    Task<IList<Event>> Search(string term, int take, IList<string>? userRoles, bool isAdmin);
    /// <summary>Ids of the role-restricted events a user with these roles may not see (none for admins).</summary>
    Task<IList<Guid>> GetHiddenIds(IList<string>? userRoles, bool isAdmin);
}
