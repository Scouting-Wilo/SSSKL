namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A page of everything that changed the caller's saldo (GET v1/saldohistory), newest first.</summary>
public class SaldoHistoryDto : PaginationObject<SaldoHistoryEntryDto>
{
    /// <summary>The caller's saldo now.</summary>
    public decimal CurrentSaldo { get; set; }
}

/// <summary>One change of the saldo.</summary>
public class SaldoHistoryEntryDto
{
    public Guid Id { get; set; }
    /// <summary>
    /// <c>order</c>, <c>topUp</c>, <c>charge</c> (an amount an admin charged), <c>transferIn</c>, <c>transferOut</c> or
    /// <c>refund</c> (an order an admin took back after a correction request: the money that came back).
    /// Clients show unknown kinds as a plain line.
    /// </summary>
    public string Kind { get; set; } = string.Empty;
    public DateTime CreatedOn { get; set; }
    /// <summary>Signed: negative took money off the saldo.</summary>
    public decimal Amount { get; set; }
    /// <summary>Orders and refunds: the product name (as it was ordered).</summary>
    public string? ProductName { get; set; }
    /// <summary>Orders and refunds: how many.</summary>
    public int? Quantity { get; set; }
    /// <summary>Top-ups and charges: the admin's description; transfers: the sender's message; refunds: the admin's note.</summary>
    public string? Description { get; set; }
    /// <summary>Transfers: the other member; orders: who placed it, when that wasn't the caller.</summary>
    public string? OtherUserId { get; set; }
    public string? OtherUserName { get; set; }
    /// <summary>The saldo right after this change; null when the list is filtered (then it can't be worked out).</summary>
    public decimal? BalanceAfter { get; set; }

    /// <summary>
    /// Orders: true when an approved correction took this order back (a <c>refund</c> line follows it). Its
    /// <see cref="Id"/> is then the correction's, not an order's.
    /// </summary>
    public bool? Refunded { get; set; }
    /// <summary>Orders: whether you can still delete it yourself (within <c>OrderSelfDeleteHours</c>).</summary>
    public bool? CanDelete { get; set; }
    /// <summary>Orders: the status of the latest correction request for it (<c>Pending</c>, <c>Approved</c>, <c>Rejected</c>), if any.</summary>
    public string? CorrectionStatus { get; set; }
}
