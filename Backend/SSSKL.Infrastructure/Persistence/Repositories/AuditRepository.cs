using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class AuditRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IAuditRepository
{
    public async Task Create(AuditEntry entry)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.AuditEntry.Add(entry);
        await context.SaveChangesAsync();
    }

    public async Task<int> DeleteCreatedBefore(DateTime cutoff)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.AuditEntry.Where(e => e.CreatedOn < cutoff).ExecuteDeleteAsync();
    }

    public async Task<IList<AuditEntry>> GetPaged(AuditFilter filter, int skip, int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await Filter(context.AuditEntry.AsNoTracking(), filter)
            .OrderByDescending(e => e.CreatedOn)
            .ThenByDescending(e => e.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
    }

    public async Task<int> GetCount(AuditFilter filter)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await Filter(context.AuditEntry, filter).CountAsync();
    }

    private static IQueryable<AuditEntry> Filter(IQueryable<AuditEntry> query, AuditFilter filter)
    {
        if (filter.Category is { } category)
        {
            var prefix = category + ".";
            query = query.Where(e => e.Action.StartsWith(prefix));
        }
        if (filter.UserId is { } userId)
            query = query.Where(e => e.ActorId == userId || e.TargetUserId == userId);
        if (filter.From is { } from)
            query = query.Where(e => e.CreatedOn >= from);
        if (filter.To is { } to)
            query = query.Where(e => e.CreatedOn < to);
        return query;
    }
}
