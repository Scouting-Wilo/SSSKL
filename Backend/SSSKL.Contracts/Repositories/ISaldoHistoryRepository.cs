namespace SSSKL.Contracts.Repositories;

/// <summary>What changed a member's saldo: an order line, a top-up or charge, or a saldo transfer.</summary>
public enum SaldoHistorySource
{
    Order,
    TopUp,
    Transfer,
    /// <summary>An order an admin took back by approving an <c>OrderCorrection</c>: the money that came back.</summary>
    Refund
}

/// <summary>
/// One change of a member's saldo, signed: orders and sent transfers are negative, top-ups and received transfers
/// positive, charges (negative top-ups) negative. An order that an approved correction took back is gone from the
/// orders, so it comes from the correction instead: once as the order (<see cref="SaldoHistoryItem.Refunded"/>, its
/// <see cref="SaldoHistoryItem.Id"/> is the correction's) and once as the <see cref="SaldoHistorySource.Refund"/>.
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
    string? OtherUserName = null,
    bool Refunded = false);

/// <summary>
/// A member's saldo changes in a period, for the monthly statement: items ordered and what they cost, top-ups,
/// charges (as a positive amount), transfers received and sent, refunds, and the saldo now.
/// </summary>
public sealed record SaldoPeriodTotals(
    string UserId,
    int Items,
    decimal Spent,
    decimal ToppedUp,
    decimal Charged,
    decimal Received,
    decimal Sent,
    decimal Refunded,
    decimal Saldo);

public interface ISaldoHistoryRepository
{
    /// <summary>
    /// Per member (not archived) who had any order, top-up, charge, transfer or refund in [<paramref name="fromUtc"/>,
    /// <paramref name="toUtc"/>): the totals of that period.
    /// </summary>
    Task<IList<SaldoPeriodTotals>> GetTotals(DateTime fromUtc, DateTime toUtc);

    /// <summary>
    /// The newest <paramref name="count"/> changes of each source the user has, newest first per source. The caller
    /// merges them: the first <paramref name="count"/> of the merge are the newest <paramref name="count"/> overall.
    /// A null <paramref name="sources"/> means every source.
    /// </summary>
    Task<IList<SaldoHistoryItem>> GetNewest(string userId, int count, IReadOnlyCollection<SaldoHistorySource>? sources);

    /// <summary>How many changes the user has in the given sources (null: every source).</summary>
    Task<int> Count(string userId, IReadOnlyCollection<SaldoHistorySource>? sources);
}
