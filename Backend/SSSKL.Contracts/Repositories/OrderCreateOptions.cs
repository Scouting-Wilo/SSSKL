using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

/// <summary>Checks <see cref="IOrderRepository.CreateRange(IEnumerable{Order}, OrderCreateOptions?)"/> makes in the same transaction.</summary>
/// <param name="MinimumSaldo">Refuse the orders (<c>ConflictException</c>) if a user's saldo would drop below this.</param>
/// <param name="RequestKey">Store this idempotency key with the orders; a key that already exists saves nothing.</param>
public sealed record OrderCreateOptions(decimal? MinimumSaldo = null, OrderRequestKey? RequestKey = null);
