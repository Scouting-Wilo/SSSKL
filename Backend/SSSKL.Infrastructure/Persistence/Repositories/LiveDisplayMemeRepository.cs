using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class LiveDisplayMemeRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : ILiveDisplayMemeRepository
{
    public async Task<IList<LiveDisplayMeme>> GetAll()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.LiveDisplayMeme
            .AsNoTracking()
            .OrderByDescending(m => m.CreatedOn)
            .ThenBy(m => m.Id)
            .ToListAsync();
    }

    public async Task<LiveDisplayMeme?> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.LiveDisplayMeme.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id);
    }

    public async Task<int> Count()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.LiveDisplayMeme.CountAsync();
    }

    public async Task Create(LiveDisplayMeme meme)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.LiveDisplayMeme.Add(meme);
        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.LiveDisplayMeme.Where(m => m.Id == id).ExecuteDeleteAsync();
    }
}
