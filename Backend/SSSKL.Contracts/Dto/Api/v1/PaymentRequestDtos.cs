namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>The admin page "Betaalverzoeken": the members who can get one, and whether WhatsApp is set up.</summary>
public class PaymentRequestOverviewDto
{
    /// <summary>False while the WhatsApp Business account isn't configured on the server; nothing can be sent then.</summary>
    public bool Configured { get; set; }
    public IList<PaymentRequestMemberDto> Members { get; set; } = [];
}

public class PaymentRequestMemberDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public decimal Saldo { get; set; }
    /// <summary>E.164 (+31612345678) or as typed before numbers were checked; null when the member has none.</summary>
    public string? PhoneNumber { get; set; }
    /// <summary>When the last payment request went out (UTC); null when never (or longer ago than the audit log keeps).</summary>
    public DateTime? LastRequestedOn { get; set; }
}

public class PaymentRequestCreateDto
{
    public IList<string> UserIds { get; set; } = [];
    /// <summary>The same amount for everyone; null asks each member for what they are short (their negative saldo).</summary>
    public decimal? Amount { get; set; }
}

public class PaymentRequestResultDto
{
    public int SentCount { get; set; }
    public int FailedCount { get; set; }
    public IList<PaymentRequestResultItemDto> Results { get; set; } = [];
}

public class PaymentRequestResultItemDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public bool Sent { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Why it wasn't sent, in Dutch.</summary>
    public string? Error { get; set; }
}

/// <summary>An admin sets a member's phone number.</summary>
public class PhoneNumberUpdateDto
{
    /// <summary>Any common notation (06 12345678, +31 6 ...); empty clears it.</summary>
    public string? PhoneNumber { get; set; }
}
