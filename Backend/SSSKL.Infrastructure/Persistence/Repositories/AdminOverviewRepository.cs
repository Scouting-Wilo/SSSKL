using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class AdminOverviewRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IAdminOverviewRepository
{
    private static readonly string[] Approved = [Roles.Admin, Roles.User, Roles.Kiosk, Roles.Reviewer];
    private static readonly string[] NotConsumers = [Roles.Kiosk, Roles.Guest, Roles.Reviewer];

    public async Task<AdminTodoCounts> GetTodoCounts(int lowStockThreshold, decimal minimumSaldo)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var pending = await context.Users.CountAsync(u => u.ArchivedOn == null
            && context.UserRoles.Any(ur => ur.UserId == u.Id && context.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Guest))
            && !context.UserRoles.Any(ur => ur.UserId == u.Id && context.Roles.Any(r => r.Id == ur.RoleId && Approved.Contains(r.Name!))));
        var corrections = await context.OrderCorrection.CountAsync(c => c.Status == OrderCorrectionStatus.Pending);
        var wishes = await context.ProductWish.CountAsync(w => w.Status == ProductWishStatus.Open);
        var lowStock = await context.Product.CountAsync(p => p.TrackStock && p.Stock <= lowStockThreshold);
        var below = await Consumers(context).CountAsync(u => u.Saldo < minimumSaldo);

        return new AdminTodoCounts(pending, corrections, wishes, lowStock, below);
    }

    public async Task<IList<MemberSaldo>> GetMembersBelow(decimal saldo)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var members = await context.Users.AsNoTracking()
            .Where(u => u.Saldo < saldo
                && !context.UserRoles.Any(ur => ur.UserId == u.Id && context.Roles.Any(r => r.Id == ur.RoleId && (r.Name == Roles.Kiosk || r.Name == Roles.Reviewer))))
            .Select(u => new MemberSaldo(u.Id, u.Name, u.Surname, u.UserName, u.Saldo,
                context.Order.Where(o => o.User.Id == u.Id).Max(o => (DateTime?)o.CreatedOn), u.ArchivedOn))
            .ToListAsync();
        // Sorted in memory: SQLite can't order by a decimal.
        return members.OrderBy(m => m.Saldo).ThenBy(m => m.UserName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<decimal> GetTotalSaldo()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        // Summed in memory: SQLite can't sum decimals in SQL, and there are only as many rows as accounts.
        var saldos = await context.Users.AsNoTracking().Select(u => u.Saldo).ToListAsync();
        return saldos.Sum();
    }

    public async Task<IList<MoneyMovement>> GetOrdersSince(DateTime fromUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Order.AsNoTracking()
            .Where(o => o.CreatedOn >= fromUtc)
            .Select(o => new MoneyMovement(o.CreatedOn, o.Paid, o.Amount))
            .ToListAsync();
    }

    public async Task<IList<MoneyMovement>> GetTopUpsSince(DateTime fromUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.TopUp.AsNoTracking()
            .Where(t => t.CreatedOn >= fromUtc)
            .Select(t => new MoneyMovement(t.CreatedOn, t.Saldo, 0))
            .ToListAsync();
    }

    /// <summary>Members who order: not archived, and with a role other than kiosk, guest or review account.</summary>
    private static IQueryable<ApplicationUser> Consumers(ApplicationDbContext context) =>
        context.Users.Where(u => u.ArchivedOn == null && context.UserRoles
            .Any(ur => ur.UserId == u.Id && context.Roles.Any(r => r.Id == ur.RoleId && !NotConsumers.Contains(r.Name!))));
}
