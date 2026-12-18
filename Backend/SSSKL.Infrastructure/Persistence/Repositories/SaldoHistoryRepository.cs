using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class SaldoHistoryRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : ISaldoHistoryRepository
{
    public async Task<IList<SaldoHistoryItem>> GetNewest(string userId, int count, IReadOnlyCollection<SaldoHistorySource>? sources)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var items = new List<SaldoHistoryItem>();

        if (Includes(sources, SaldoHistorySource.Order))
        {
            var orders = await context.Order
                .AsNoTracking()
                .Where(o => o.User.Id == userId)
                .OrderByDescending(o => o.CreatedOn)
                .Take(count)
                .Select(o => new
                {
                    o.Id,
                    o.CreatedOn,
                    o.Paid,
                    o.ProductNaam,
                    o.Amount,
                    o.PlacedById,
                    PlacedBy = context.Users.Where(u => u.Id == o.PlacedById).Select(u => new NameParts(u.Name, u.Surname, u.UserName)).FirstOrDefault()
                })
                .ToListAsync();
            items.AddRange(orders.Select(o => new SaldoHistoryItem(
                o.Id, SaldoHistorySource.Order, o.CreatedOn, -o.Paid,
                ProductName: o.ProductNaam,
                Quantity: o.Amount,
                // Only when someone else placed it: "besteld door ..."
                OtherUserId: o.PlacedById is not null && o.PlacedById != userId ? o.PlacedById : null,
                OtherUserName: o.PlacedById is not null && o.PlacedById != userId ? FullName(o.PlacedBy) : null)));
        }

        if (Includes(sources, SaldoHistorySource.TopUp))
        {
            var topUps = await context.TopUp
                .AsNoTracking()
                .Where(t => t.User.Id == userId)
                .OrderByDescending(t => t.CreatedOn)
                .Take(count)
                .Select(t => new SaldoHistoryItem(t.Id, SaldoHistorySource.TopUp, t.CreatedOn, t.Saldo, null, 0, t.Description, null, null))
                .ToListAsync();
            items.AddRange(topUps);
        }

        if (Includes(sources, SaldoHistorySource.Transfer))
        {
            var transfers = await context.SaldoTransfer
                .AsNoTracking()
                .Where(t => t.SenderId == userId || t.RecipientId == userId)
                .OrderByDescending(t => t.CreatedOn)
                .Take(count)
                .Select(t => new
                {
                    t.Id,
                    t.CreatedOn,
                    t.Amount,
                    t.Message,
                    Incoming = t.RecipientId == userId,
                    t.SenderId,
                    Sender = new NameParts(t.Sender.Name, t.Sender.Surname, t.Sender.UserName),
                    t.RecipientId,
                    Recipient = new NameParts(t.Recipient.Name, t.Recipient.Surname, t.Recipient.UserName)
                })
                .ToListAsync();
            items.AddRange(transfers.Select(t => new SaldoHistoryItem(
                t.Id, SaldoHistorySource.Transfer, t.CreatedOn, t.Incoming ? t.Amount : -t.Amount,
                Description: t.Message,
                OtherUserId: t.Incoming ? t.SenderId : t.RecipientId,
                OtherUserName: FullName(t.Incoming ? t.Sender : t.Recipient))));
        }

        return items;
    }

    public async Task<int> Count(string userId, IReadOnlyCollection<SaldoHistorySource>? sources)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var total = 0;
        if (Includes(sources, SaldoHistorySource.Order))
        {
            total += await context.Order.CountAsync(o => o.User.Id == userId);
        }
        if (Includes(sources, SaldoHistorySource.TopUp))
        {
            total += await context.TopUp.CountAsync(t => t.User.Id == userId);
        }
        if (Includes(sources, SaldoHistorySource.Transfer))
        {
            total += await context.SaldoTransfer.CountAsync(t => t.SenderId == userId || t.RecipientId == userId);
        }
        return total;
    }

    private sealed record NameParts(string? Name, string? Surname, string? UserName);

    /// <summary><see cref="ApplicationUser.FullName"/> is computed, so EF can't translate it: build it in memory.</summary>
    private static string? FullName(NameParts? parts)
        => parts is null ? null : new ApplicationUser { Name = parts.Name ?? string.Empty, Surname = parts.Surname ?? string.Empty, UserName = parts.UserName }.FullName;

    private static bool Includes(IReadOnlyCollection<SaldoHistorySource>? sources, SaldoHistorySource source)
        => sources is null || sources.Contains(source);
}
