using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class OrderCorrectionRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IOrderCorrectionRepository
{
    public async Task Create(OrderCorrection correction)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.OrderCorrection.Add(correction);
        await context.SaveChangesAsync();
    }

    public async Task<OrderCorrection> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.OrderCorrection
                   .Include(c => c.User)
                   .Include(c => c.HandledBy)
                   .SingleOrDefaultAsync(c => c.Id == id)
               ?? throw new NotFoundException("Order correction not found");
    }

    public async Task<IList<OrderCorrection>> GetPaged(OrderCorrectionStatus? status, int skip, int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await Filter(context, status)
            .Include(c => c.User)
            .Include(c => c.HandledBy)
            .OrderByDescending(c => c.CreatedOn)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
    }

    public async Task<int> GetCount(OrderCorrectionStatus? status)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await Filter(context, status).CountAsync();
    }

    public async Task<IDictionary<Guid, OrderCorrectionStatus>> GetLatestStatusByOrderIds(IEnumerable<Guid> orderIds)
    {
        var ids = orderIds.Distinct().ToList();
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var rows = await context.OrderCorrection
            .Where(c => c.OrderId != null && ids.Contains(c.OrderId.Value))
            .Select(c => new { OrderId = c.OrderId!.Value, c.Status, c.CreatedOn })
            .ToListAsync();

        return rows
            .GroupBy(r => r.OrderId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.CreatedOn).First().Status);
    }

    public async Task<bool> Resolve(Guid id, OrderCorrectionStatus status, string handledById, string? note, DateTime handledOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        // Conditional update: only the first of two concurrent admins changes the row.
        var updated = await context.OrderCorrection
            .Where(c => c.Id == id && c.Status == OrderCorrectionStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Status, status)
                .SetProperty(c => c.HandledById, handledById)
                .SetProperty(c => c.HandledOn, handledOn)
                .SetProperty(c => c.AdminNote, note));
        return updated == 1;
    }

    private static IQueryable<OrderCorrection> Filter(ApplicationDbContext context, OrderCorrectionStatus? status) =>
        status is { } s ? context.OrderCorrection.Where(c => c.Status == s) : context.OrderCorrection;
}
