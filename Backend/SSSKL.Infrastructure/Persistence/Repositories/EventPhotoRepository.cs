using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class EventPhotoRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IEventPhotoRepository
{
    public async Task<IList<EventPhoto>> GetForEvent(Guid eventId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventPhoto
            .AsNoTracking()
            .Include(p => p.UploadedBy)
            .Where(p => p.EventId == eventId)
            .OrderBy(p => p.CreatedOn)
            .ThenBy(p => p.Id)
            .ToListAsync();
    }

    public async Task<EventPhoto?> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventPhoto.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<int> CountForEvent(Guid eventId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventPhoto.CountAsync(p => p.EventId == eventId);
    }

    public async Task Add(EventPhoto photo)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.EventPhoto.Add(photo);
        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.EventPhoto.Where(p => p.Id == id).ExecuteDeleteAsync();
    }

    public async Task<IList<EventPhoto>> GetCreatedBefore(DateTime before)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventPhoto.AsNoTracking().Where(p => p.CreatedOn < before).ToListAsync();
    }
}
