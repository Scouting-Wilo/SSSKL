namespace SSSKL.Contracts.Repositories;

/// <summary>What waits for an admin ("Te doen").</summary>
public sealed record AdminTodoCounts(
    int PendingAccounts,
    int OpenCorrections,
    int OpenProductWishes,
    int LowStockProducts,
    int MembersBelowMinimum);

/// <summary>A member's saldo, with their name parts and when they last ordered.</summary>
public sealed record MemberSaldo(
    string UserId,
    string? Name,
    string? Surname,
    string? UserName,
    decimal Saldo,
    DateTime? LastOrderOn,
    DateTime? ArchivedOn);

/// <summary>One order line (<see cref="Amount"/> paid, <see cref="Items"/> items) or top-up (signed, items 0).</summary>
public sealed record MoneyMovement(DateTime CreatedOn, decimal Amount, int Items);

/// <summary>Counts and money overviews for the admin pages "Te doen" and "Penningmeester".</summary>
public interface IAdminOverviewRepository
{
    /// <summary>The numbers behind "Te doen": what waits for an admin.</summary>
    /// <param name="lowStockThreshold">Products whose stock is tracked and at most this count as low.</param>
    /// <param name="minimumSaldo">Members (not archived, pending, kiosk or review accounts) below this count.</param>
    Task<AdminTodoCounts> GetTodoCounts(int lowStockThreshold, decimal minimumSaldo);

    /// <summary>
    /// Every account with a saldo below <paramref name="saldo"/>, archived ones included (their debt is still owed),
    /// kiosk and review accounts left out. Lowest saldo first.
    /// </summary>
    Task<IList<MemberSaldo>> GetMembersBelow(decimal saldo);

    /// <summary>The sum of every account's saldo (what the club holds for its members; negative: what it is owed).</summary>
    Task<decimal> GetTotalSaldo();

    /// <summary>Order lines since <paramref name="fromUtc"/>.</summary>
    Task<IList<MoneyMovement>> GetOrdersSince(DateTime fromUtc);

    /// <summary>Top-ups and charges (negative) since <paramref name="fromUtc"/>.</summary>
    Task<IList<MoneyMovement>> GetTopUpsSince(DateTime fromUtc);
}
