using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class YearInReviewRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IYearInReviewRepository
{
    public async Task<IList<YearOrder>> GetOrders(string userId, DateTime fromUtc, DateTime toUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Order
            .AsNoTracking()
            .Where(o => o.User.Id == userId && o.CreatedOn >= fromUtc && o.CreatedOn < toUtc)
            .OrderBy(o => o.CreatedOn)
            .Select(o => new YearOrder(
                o.CreatedOn,
                o.Product != null ? o.Product.Id : null,
                o.ProductNaam,
                o.Product != null ? o.Product.ImageId : null,
                o.Amount,
                o.Paid))
            .ToListAsync();
    }

    public async Task<IList<int>> GetItemTotalsPerUser(DateTime fromUtc, DateTime toUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Order
            .AsNoTracking()
            .Where(o => o.CreatedOn >= fromUtc && o.CreatedOn < toUtc)
            .GroupBy(o => o.User.Id)
            .Select(g => g.Sum(o => o.Amount))
            .ToListAsync();
    }

    public async Task<int> CountEventsAttended(string userId, DateTime fromUtc, DateTime toUtc, DateTime nowUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventResponse
            .AsNoTracking()
            .CountAsync(r => r.UserId == userId
                             && r.Status == EventResponseStatus.Accepted
                             && r.Event.StartDateTime >= fromUtc
                             && r.Event.StartDateTime < toUtc
                             && r.Event.StartDateTime <= nowUtc);
    }

    public async Task<YearQuote?> GetBestQuote(string userId, DateTime fromUtc, DateTime toUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Quote
            .AsNoTracking()
            .Where(q => q.DateSaid >= fromUtc && q.DateSaid < toUtc
                        && q.Authors.Any(a => a.ApplicationUserId == userId))
            .Select(q => new { q.Id, q.Text, q.DateSaid, Votes = context.QuoteVote.Count(v => v.QuoteId == q.Id) })
            .OrderByDescending(q => q.Votes)
            .ThenByDescending(q => q.DateSaid)
            .Select(q => new YearQuote(q.Id, q.Text, q.Votes))
            .FirstOrDefaultAsync();
    }

    public async Task<decimal> GetTopUpTotal(string userId, DateTime fromUtc, DateTime toUtc)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var amounts = await context.TopUp
            .AsNoTracking()
            .Where(t => t.User.Id == userId && t.CreatedOn >= fromUtc && t.CreatedOn < toUtc && t.Saldo > 0)
            .Select(t => t.Saldo)
            .ToListAsync();
        // Summed here: SQLite can't sum decimals in the database.
        return amounts.Sum();
    }
}
