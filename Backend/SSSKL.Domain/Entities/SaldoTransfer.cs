namespace SSSKL.Domain.Entities;

/// <summary>
/// Saldo a member sent to another member. Unlike an order it may never take the sender's saldo below zero; the
/// repository checks that and moves the money in one transaction. Users are archived, never deleted, so both
/// sides stay for the bookkeeping.
/// </summary>
public class SaldoTransfer : BaseModel
{
    public const int MaxMessageLength = 100;
    /// <summary>The longest stored <see cref="RequestKey"/>: a user id (36) plus the client's key (at most 100).</summary>
    public const int MaxRequestKeyLength = 200;

    public string SenderId { get; set; } = string.Empty;
    public ApplicationUser Sender { get; set; } = default!;

    public string RecipientId { get; set; } = string.Empty;
    public ApplicationUser Recipient { get; set; } = default!;

    /// <summary>Positive, at most 2 decimals.</summary>
    public decimal Amount { get; set; }

    /// <summary>The sender's note to the recipient, e.g. "Pizza van gisteren"; optional.</summary>
    public string? Message { get; set; }

    /// <summary>
    /// The sender's id and the client's <c>Idempotency-Key</c>, so a retry of the same request returns this transfer
    /// instead of sending the money twice. Null when the client sent no key.
    /// </summary>
    public string? RequestKey { get; set; }
}
