namespace SSSKL.Contracts.Repositories;

/// <summary>What changed a member's saldo: an order line, a top-up or charge, or a saldo transfer.</summary>
public enum SaldoHistorySource
{
    Order,
    TopUp,
    Transfer
}

/// <summary>
/// One change of a member's saldo, signed: orders and sent transfers are negative, top-ups and received transfers
/// positive, charges (negative top-ups) negative.
/// </summary>
public sealed record SaldoHistoryItem(
    Guid Id,
    SaldoHistorySource Source,
    DateTime CreatedOn,
    decimal Amount,
    string? ProductName = null,
    int Quantity = 0,
    string? Description = null,
    string? OtherUserId = null,
    string? OtherUserName = null);

public interface ISaldoHistoryRepository
{
    /// <summary>
    /// The newest <paramref name="count"/> changes of each source the user has, newest first per source. The caller
    /// merges them: the first <paramref name="count"/> of the merge are the newest <paramref name="count"/> overall.
    /// A null <paramref name="sources"/> means every source.
    /// </summary>
    Task<IList<SaldoHistoryItem>> GetNewest(string userId, int count, IReadOnlyCollection<SaldoHistorySource>? sources);

    /// <summary>How many changes the user has in the given sources (null: every source).</summary>
    Task<int> Count(string userId, IReadOnlyCollection<SaldoHistorySource>? sources);
}
