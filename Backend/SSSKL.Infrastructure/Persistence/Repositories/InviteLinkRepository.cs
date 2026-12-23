using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class InviteLinkRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IInviteLinkRepository
{
    public async Task<IList<InviteLink>> GetRecent(int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.InviteLink.AsNoTracking()
            .OrderByDescending(l => l.CreatedOn)
            .Take(take)
            .ToListAsync();
    }

    public async Task<InviteLink?> GetByCode(string code)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.InviteLink.AsNoTracking().FirstOrDefaultAsync(l => l.Code == code);
    }

    public async Task Add(InviteLink link)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.InviteLink.Add(link);
        await context.SaveChangesAsync();
    }

    public async Task<bool> Revoke(Guid id, DateTime revokedOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var updated = await context.InviteLink
            .Where(l => l.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.RevokedOn, l => l.RevokedOn ?? revokedOn));
        return updated > 0;
    }

    public async Task<bool> TryUse(string code, DateTime nowUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var updated = await context.InviteLink
            .Where(l => l.Code == code && l.RevokedOn == null && l.ExpiresOn > nowUtc
                        && (l.MaxUses == null || l.UseCount < l.MaxUses))
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.UseCount, l => l.UseCount + 1));
        return updated == 1;
    }
}
