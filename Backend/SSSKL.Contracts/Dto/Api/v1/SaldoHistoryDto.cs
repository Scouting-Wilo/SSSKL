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
    /// <c>order</c>, <c>topUp</c>, <c>charge</c> (an amount an admin charged), <c>transferIn</c> or <c>transferOut</c>.
    /// Clients show unknown kinds as a plain line.
    /// </summary>
    public string Kind { get; set; } = string.Empty;
    public DateTime CreatedOn { get; set; }
    /// <summary>Signed: negative took money off the saldo.</summary>
    public decimal Amount { get; set; }
    /// <summary>Orders: the product name (as it was ordered).</summary>
    public string? ProductName { get; set; }
    /// <summary>Orders: how many.</summary>
    public int? Quantity { get; set; }
    /// <summary>Top-ups and charges: the admin's description; transfers: the sender's message.</summary>
    public string? Description { get; set; }
    /// <summary>Transfers: the other member; orders: who placed it, when that wasn't the caller.</summary>
    public string? OtherUserId { get; set; }
    public string? OtherUserName { get; set; }
    /// <summary>The saldo right after this change; null when the list is filtered (then it can't be worked out).</summary>
    public decimal? BalanceAfter { get; set; }
}
