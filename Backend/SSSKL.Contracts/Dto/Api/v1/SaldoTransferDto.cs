namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>Sends <see cref="Amount"/> of the caller's saldo to <see cref="RecipientId"/> (POST v1/saldotransfer).</summary>
public class SaldoTransferCreateDto
{
    public string RecipientId { get; set; } = string.Empty;
    /// <summary>Positive, at most 2 decimals, and at most the sender's saldo.</summary>
    public decimal Amount { get; set; }
    /// <summary>Optional note for the recipient, at most 100 characters.</summary>
    public string? Message { get; set; }
}

/// <summary>A transfer the caller sent or received.</summary>
public class SaldoTransferDto
{
    public Guid Id { get; set; }
    public DateTime CreatedOn { get; set; }
    public decimal Amount { get; set; }
    public string? Message { get; set; }
    public string SenderId { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string RecipientId { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    /// <summary>True when the caller received it (the saldo went up), false when they sent it.</summary>
    public bool Incoming { get; set; }
}

/// <summary>A member who can receive saldo.</summary>
public class SaldoTransferRecipientDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public Guid? ProfileImageId { get; set; }
}
