using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class ProductWishRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IProductWishRepository
{
    public async Task<IList<ProductWishWithVotes>> GetAll(ProductWishStatus? status, string userId, int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var query = context.ProductWish.AsNoTracking();
        if (status != null)
        {
            query = query.Where(w => w.Status == status);
        }

        var rows = await query
            .Select(w => new
            {
                Wish = w,
                w.CreatedBy,
                VoteCount = context.ProductWishVote.Count(v => v.ProductWishId == w.Id),
                HasVoted = context.ProductWishVote.Any(v => v.ProductWishId == w.Id && v.UserId == userId),
            })
            .OrderByDescending(x => x.VoteCount)
            .ThenBy(x => x.Wish.CreatedOn)
            .Take(take)
            .ToListAsync();
        return rows.Select(r => ToResult(r.Wish, r.CreatedBy, r.VoteCount, r.HasVoted)).ToList();
    }

    public async Task<ProductWishWithVotes?> GetById(Guid id, string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var row = await context.ProductWish.AsNoTracking()
            .Where(w => w.Id == id)
            .Select(w => new
            {
                Wish = w,
                w.CreatedBy,
                VoteCount = context.ProductWishVote.Count(v => v.ProductWishId == w.Id),
                HasVoted = context.ProductWishVote.Any(v => v.ProductWishId == w.Id && v.UserId == userId),
            })
            .SingleOrDefaultAsync();
        return row == null ? null : ToResult(row.Wish, row.CreatedBy, row.VoteCount, row.HasVoted);
    }

    private static ProductWishWithVotes ToResult(ProductWish wish, ApplicationUser? createdBy, int voteCount, bool hasVoted)
    {
        wish.CreatedBy = createdBy;
        return new ProductWishWithVotes(wish, voteCount, hasVoted);
    }

    public async Task<ProductWish?> FindOpenByName(string name)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        // ToLower: PostgreSQL compares text case-sensitively.
        var lower = name.ToLower();
        return await context.ProductWish.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Status == ProductWishStatus.Open && w.Name.ToLower() == lower);
    }

    public async Task<int> CountOpenCreatedBy(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.ProductWish.CountAsync(w => w.CreatedById == userId && w.Status == ProductWishStatus.Open);
    }

    public async Task Add(ProductWish wish)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.ProductWish.Add(wish);
        context.ProductWishVote.Add(new ProductWishVote { ProductWishId = wish.Id, UserId = wish.CreatedById });
        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.ProductWishVote.Where(v => v.ProductWishId == id).ExecuteDeleteAsync();
        await context.ProductWish.Where(w => w.Id == id).ExecuteDeleteAsync();
    }

    public async Task<bool> ToggleVote(Guid id, string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var removed = await context.ProductWishVote
            .Where(v => v.ProductWishId == id && v.UserId == userId)
            .ExecuteDeleteAsync();
        if (removed > 0)
        {
            return false;
        }

        context.ProductWishVote.Add(new ProductWishVote { ProductWishId = id, UserId = userId });
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // A double tap: the other request added the vote first (unique index), so the user has a vote.
        }
        return true;
    }

    public async Task SetStatus(Guid id, ProductWishStatus status, DateTime changedOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.ProductWish.Where(w => w.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.Status, status).SetProperty(w => w.StatusChangedOn, changedOn));
    }

    public async Task<IList<string>> GetInterestedUserIds(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var voters = await context.ProductWishVote.Where(v => v.ProductWishId == id).Select(v => v.UserId).ToListAsync();
        var creator = await context.ProductWish.Where(w => w.Id == id).Select(w => w.CreatedById).SingleOrDefaultAsync();
        if (creator != null)
        {
            voters.Add(creator);
        }
        return voters.Distinct().ToList();
    }
}
