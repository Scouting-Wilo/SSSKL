namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>How members top up their saldo ("Zo waardeer je op" on Mijn saldo), from the global settings.</summary>
public class TopUpInstructionsDto
{
    /// <summary>True when an admin filled in at least one of the fields below.</summary>
    public bool Configured { get; set; }
    /// <summary>Plain text; line breaks are kept.</summary>
    public string? Text { get; set; }
    public string? Iban { get; set; }
    public string? AccountName { get; set; }
    /// <summary>An https link to pay with (bunq.me, Tikkie, ...); null when not set or not https.</summary>
    public string? PaymentLink { get; set; }
    /// <summary>Show <see cref="PaymentLink"/> as a QR code (the website, on a computer).</summary>
    public bool ShowQr { get; set; }
}
