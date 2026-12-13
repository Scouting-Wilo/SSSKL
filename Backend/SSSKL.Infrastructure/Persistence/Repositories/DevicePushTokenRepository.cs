using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class DevicePushTokenRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IDevicePushTokenRepository
{
    public async Task Upsert(string userId, string token, DevicePlatform platform)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var existing = await context.DevicePushToken.FirstOrDefaultAsync(t => t.Token == token);
        var now = DateTime.UtcNow;

        if (existing == null)
        {
            context.DevicePushToken.Add(new DevicePushToken
            {
                UserId = userId,
                Token = token,
                Platform = platform,
                CreatedOn = now,
                UpdatedOn = now
            });
        }
        else
        {
            // One device, one user: whoever signed in last on it gets its pushes.
            existing.UserId = userId;
            existing.Platform = platform;
            existing.UpdatedOn = now;
        }

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException) when (existing == null)
        {
            // Registered twice at once (app start and resume): the other request stored it already.
        }
    }

    public async Task Delete(string userId, string token)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.DevicePushToken
            .Where(t => t.UserId == userId && t.Token == token)
            .ExecuteDeleteAsync();
    }

    public async Task<IList<DevicePushToken>> GetForUser(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.DevicePushToken
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .ToListAsync();
    }

    public async Task<bool> DeleteById(string userId, Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.DevicePushToken.Where(t => t.UserId == userId && t.Id == id).ExecuteDeleteAsync() > 0;
    }

    public async Task DeleteAllForUser(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.DevicePushToken.Where(t => t.UserId == userId).ExecuteDeleteAsync();
    }

    public async Task<int> DeleteNotUpdatedSince(DateTime cutoff)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.DevicePushToken.Where(t => t.UpdatedOn < cutoff).ExecuteDeleteAsync();
    }

    public async Task DeleteTokens(IEnumerable<string> tokens)
    {
        var list = tokens.Distinct(StringComparer.Ordinal).ToList();
        if (list.Count == 0) return;

        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.DevicePushToken
            .Where(t => list.Contains(t.Token))
            .ExecuteDeleteAsync();
    }
}
