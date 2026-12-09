using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IPushSubscriptionRepository
{
    // Creates the subscription, or refreshes the keys when the user already has one for the endpoint
    Task Upsert(PushSubscription subscription);
    Task Delete(string userId, string endpoint);

    Task<IList<PushSubscription>> GetForUser(string userId);

    /// <summary>Removes one of the user's subscriptions; false when the user has none with that id.</summary>
    Task<bool> DeleteById(string userId, Guid id);

    Task DeleteAllForUser(string userId);
}
