using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class PushSubscriptionRepository(ApplicationDbContext dbContext) : IPushSubscriptionRepository
{
    public async Task Upsert(PushSubscription subscription)
    {
        var existing = await dbContext.PushSubscription
            .FirstOrDefaultAsync(s => s.UserId == subscription.UserId && s.Endpoint == subscription.Endpoint);

        if (existing == null)
        {
            dbContext.PushSubscription.Add(subscription);
        }
        else
        {
            existing.P256dh = subscription.P256dh;
            existing.Auth = subscription.Auth;
        }

        await dbContext.SaveChangesAsync();
    }

    public async Task<IList<PushSubscription>> GetForUser(string userId) =>
        await dbContext.PushSubscription.AsNoTracking().Where(s => s.UserId == userId).ToListAsync();

    public async Task<bool> DeleteById(string userId, Guid id) =>
        await dbContext.PushSubscription.Where(s => s.UserId == userId && s.Id == id).ExecuteDeleteAsync() > 0;

    public Task DeleteAllForUser(string userId) =>
        dbContext.PushSubscription.Where(s => s.UserId == userId).ExecuteDeleteAsync();

    public async Task Delete(string userId, string endpoint)
    {
        var subscription = await dbContext.PushSubscription
            .FirstOrDefaultAsync(s => s.UserId == userId && s.Endpoint == endpoint);

        if (subscription != null)
        {
            dbContext.PushSubscription.Remove(subscription);
            await dbContext.SaveChangesAsync();
        }
    }
}
