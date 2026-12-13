using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IEventPollRepository
{
    /// <summary>The polls the user may see (all for admins), open ones first, newest first, with options and votes.</summary>
    Task<IList<EventPoll>> GetAll(int skip, int take, IList<string>? userRoles, bool isAdmin);
    Task<int> GetCount(IList<string>? userRoles, bool isAdmin);
    /// <summary>The poll with its creator, roles, options and votes (with their users); null when it doesn't exist.</summary>
    Task<EventPoll?> GetById(Guid id);
    Task Add(EventPoll poll);
    /// <summary>Saves the title, description, deadline, roles and options (options left out are removed with their answers).</summary>
    Task Update(EventPoll poll);
    Task Delete(Guid id);
    /// <summary>Adds or changes the user's answer to the option.</summary>
    Task SetVote(Guid optionId, string userId, EventPollAnswer answer, DateTime now);
    Task Close(Guid id, Guid chosenOptionId, DateTime closedOn);
    /// <summary>Links the poll to the event planned with it.</summary>
    Task LinkEvent(Guid id, Guid eventId);
    /// <summary>Open polls whose deadline falls in [from, to) and whose reminder hasn't been sent, with roles and votes.</summary>
    Task<IList<EventPoll>> GetDueForReminder(DateTime from, DateTime to);
    Task MarkReminderSent(Guid id, DateTime sentOn);
}
