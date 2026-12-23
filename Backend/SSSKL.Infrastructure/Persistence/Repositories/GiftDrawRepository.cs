using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class GiftDrawRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IGiftDrawRepository
{
    public async Task<IList<GiftDrawWithParticipants>> GetAll(int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var draws = await context.GiftDraw.AsNoTracking()
            .Include(d => d.CreatedBy)
            .OrderByDescending(d => d.CreatedOn)
            .Take(take)
            .ToListAsync();
        var ids = draws.Select(d => d.Id).ToList();
        var participants = await context.GiftDrawParticipant.AsNoTracking()
            .Include(p => p.User)
            .Where(p => ids.Contains(p.GiftDrawId))
            .ToListAsync();
        var byDraw = participants.ToLookup(p => p.GiftDrawId);
        return draws.Select(d => new GiftDrawWithParticipants(d, byDraw[d.Id].ToList())).ToList();
    }

    public async Task<GiftDrawWithParticipants?> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var draw = await context.GiftDraw.AsNoTracking()
            .Include(d => d.CreatedBy)
            .SingleOrDefaultAsync(d => d.Id == id);
        if (draw == null)
        {
            return null;
        }

        var participants = await context.GiftDrawParticipant.AsNoTracking()
            .Include(p => p.User)
            .Where(p => p.GiftDrawId == id)
            .ToListAsync();
        return new GiftDrawWithParticipants(draw, participants);
    }

    public async Task Add(GiftDraw draw, bool creatorJoins)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.GiftDraw.Add(draw);
        if (creatorJoins)
        {
            context.GiftDrawParticipant.Add(new GiftDrawParticipant { GiftDrawId = draw.Id, UserId = draw.CreatedById });
        }
        await context.SaveChangesAsync();
    }

    public async Task Update(Guid id, string name, string? description, decimal? budget, DateOnly? exchangeOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.GiftDraw.Where(d => d.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Name, name)
                .SetProperty(d => d.Description, description)
                .SetProperty(d => d.Budget, budget)
                .SetProperty(d => d.ExchangeOn, exchangeOn));
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.GiftDrawParticipant.Where(p => p.GiftDrawId == id).ExecuteDeleteAsync();
        await context.GiftDraw.Where(d => d.Id == id).ExecuteDeleteAsync();
    }

    public async Task<bool> AddParticipant(Guid drawId, string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        if (await context.GiftDrawParticipant.AnyAsync(p => p.GiftDrawId == drawId && p.UserId == userId))
        {
            return false;
        }

        var participant = new GiftDrawParticipant { GiftDrawId = drawId, UserId = userId };
        context.GiftDrawParticipant.Add(participant);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // A double tap: the other request added them first (unique index).
            return false;
        }

        // The organiser may have drawn between the caller's check and this insert: then nobody drew this member.
        if (await context.GiftDraw.AnyAsync(d => d.Id == drawId && d.DrawnOn != null)
            && !await context.GiftDrawParticipant.AnyAsync(p => p.Id == participant.Id && p.RecipientId != null))
        {
            await context.GiftDrawParticipant.Where(p => p.Id == participant.Id).ExecuteDeleteAsync();
            throw new ConflictException(AlreadyDrawnMessage);
        }
        return true;
    }

    public async Task<bool> RemoveParticipant(Guid drawId, string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var removed = await context.GiftDrawParticipant
            .Where(p => p.GiftDrawId == drawId && p.UserId == userId && p.GiftDraw.DrawnOn == null)
            .ExecuteDeleteAsync();
        return removed > 0;
    }

    public async Task SetWishlist(Guid drawId, string userId, string? wishlist)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.GiftDrawParticipant
            .Where(p => p.GiftDrawId == drawId && p.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Wishlist, wishlist));
    }

    public async Task<bool> SaveDraw(Guid drawId, IReadOnlyDictionary<string, string> recipients, DateTime drawnOn)
    {
        await using var strategyContext = await dbContextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var context = await dbContextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync();

            // Conditional, so two organisers drawing at once can't both store a draw.
            var marked = await context.GiftDraw
                .Where(d => d.Id == drawId && d.DrawnOn == null)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.DrawnOn, drawnOn));
            if (marked == 0)
            {
                return false;
            }

            // Someone joined or left while the lots were shuffled: draw again rather than leave someone out.
            var current = await context.GiftDrawParticipant
                .Where(p => p.GiftDrawId == drawId)
                .Select(p => p.UserId)
                .ToListAsync();
            if (current.Count != recipients.Count || !current.All(recipients.ContainsKey))
            {
                return false;
            }

            foreach (var (giver, recipient) in recipients)
            {
                await context.GiftDrawParticipant
                    .Where(p => p.GiftDrawId == drawId && p.UserId == giver)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.RecipientId, recipient));
            }

            await transaction.CommitAsync();
            return true;
        });
    }

    public async Task ResetDraw(Guid drawId)
    {
        await using var strategyContext = await dbContextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await dbContextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.GiftDrawParticipant
                .Where(p => p.GiftDrawId == drawId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.RecipientId, (string?)null));
            await context.GiftDraw
                .Where(d => d.Id == drawId)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.DrawnOn, (DateTime?)null));
            await transaction.CommitAsync();
        });
    }

    internal const string AlreadyDrawnMessage = "Er is al geloot. Vraag de organisator om de trekking terug te draaien.";
}
