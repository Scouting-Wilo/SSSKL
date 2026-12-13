using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class SaldoTransferRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : ISaldoTransferRepository
{
    public const string InsufficientSaldoMessage = "Je saldo is niet hoog genoeg voor dit bedrag.";
    public const string RecipientGoneMessage = "Dit lid kan geen saldo ontvangen.";

    public async Task<SaldoTransfer> Create(SaldoTransfer transfer)
    {
        if (transfer.Amount <= 0) throw new ArgumentException("Bedrag moet groter dan 0 zijn.");
        if (transfer.SenderId == transfer.RecipientId) throw new ArgumentException("Je kunt geen saldo naar jezelf sturen.");

        if (transfer.RequestKey != null && await GetByRequestKey(transfer.RequestKey) is { } earlier)
            return earlier;

        var amount = transfer.Amount;
        var senderId = transfer.SenderId;
        var recipientId = transfer.RecipientId;

        await using var strategyContext = await dbContextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        var created = await strategy.ExecuteAsync(async () =>
        {
            await using var context = await dbContextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync();

            // Inserted first: a concurrent request with the same key waits on this row's lock and then fails on the
            // unique index, so only one of them moves the money.
            context.SaldoTransfer.Add(transfer);
            try
            {
                await context.SaveChangesAsync();
            }
            catch (DbUpdateException) when (transfer.RequestKey != null)
            {
                return false;
            }

            // Both rows in id order, so A→B and B→A at the same moment can't deadlock. Atomic UPDATE ... SET x = x ± a
            // statements: the sender's only matches while the result stays at or above zero (transfers, unlike
            // orders, never go into the red), so two transfers at once can't both spend the same money.
            foreach (var userId in new[] { senderId, recipientId }.Order(StringComparer.Ordinal))
            {
                if (userId == senderId)
                {
                    var debited = await context.Users
                        .Where(u => u.Id == senderId && u.ArchivedOn == null && u.Saldo - amount >= 0)
                        .ExecuteUpdateAsync(s => s.SetProperty(u => u.Saldo, u => u.Saldo - amount));
                    if (debited == 0) throw new ConflictException(InsufficientSaldoMessage);
                }
                else
                {
                    var credited = await context.Users
                        .Where(u => u.Id == recipientId && u.ArchivedOn == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(u => u.Saldo, u => u.Saldo + amount));
                    if (credited == 0) throw new NotFoundException(RecipientGoneMessage);
                }
            }

            await transaction.CommitAsync();
            return true;
        });

        if (created) return transfer;

        // The same key won a moment ago: return what it booked.
        return await GetByRequestKey(transfer.RequestKey!)
               ?? throw new ConflictException("Deze overboeking kon niet worden opgeslagen. Probeer het opnieuw.");
    }

    public async Task<SaldoTransfer?> GetByRequestKey(string requestKey)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.SaldoTransfer
            .AsNoTracking()
            .Include(t => t.Sender)
            .Include(t => t.Recipient)
            .FirstOrDefaultAsync(t => t.RequestKey == requestKey);
    }

    public async Task<IList<SaldoTransfer>> GetPersonal(string userId, int skip, int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.SaldoTransfer
            .AsNoTracking()
            .Include(t => t.Sender)
            .Include(t => t.Recipient)
            .Where(t => t.SenderId == userId || t.RecipientId == userId)
            .OrderByDescending(t => t.CreatedOn)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
    }

    public async Task<int> GetPersonalCount(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.SaldoTransfer.CountAsync(t => t.SenderId == userId || t.RecipientId == userId);
    }
}
