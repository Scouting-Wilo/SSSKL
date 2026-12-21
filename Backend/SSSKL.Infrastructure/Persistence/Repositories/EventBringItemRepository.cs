using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class EventBringItemRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IEventBringItemRepository
{
    public async Task<IList<EventBringItem>> GetForEvent(Guid eventId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventBringItem
            .AsNoTracking()
            .Include(i => i.ClaimedBy)
            .Where(i => i.EventId == eventId)
            .OrderBy(i => i.CreatedOn).ThenBy(i => i.Name)
            .ToListAsync();
    }

    public async Task<EventBringItem?> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventBringItem.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id);
    }

    public async Task Add(EventBringItem item)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.EventBringItem.AddAsync(item);
        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.EventBringItem.Where(i => i.Id == id).ExecuteDeleteAsync();
    }

    public async Task<bool> TryClaim(Guid id, string userId, DateTime claimedOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        // One statement, so two members tapping at once can't both get it.
        var updated = await context.EventBringItem
            .Where(i => i.Id == id && (i.ClaimedById == null || i.ClaimedById == userId))
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.ClaimedById, userId).SetProperty(i => i.ClaimedOn, claimedOn));
        return updated > 0;
    }

    public async Task<bool> Unclaim(Guid id, string? onlyFor)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var query = context.EventBringItem.Where(i => i.Id == id && i.ClaimedById != null);
        if (onlyFor != null)
        {
            query = query.Where(i => i.ClaimedById == onlyFor);
        }
        var updated = await query.ExecuteUpdateAsync(s =>
            s.SetProperty(i => i.ClaimedById, (string?)null).SetProperty(i => i.ClaimedOn, (DateTime?)null));
        return updated > 0;
    }
}
