namespace SSSKL.Contracts.Services;

/// <summary>
/// Sends WhatsApp messages through the WhatsApp Business Cloud API (Meta), from the club's own WhatsApp Business
/// number. Messages a business starts must use a template Meta approved, so this only sends the payment request template.
/// </summary>
public interface IWhatsAppSender
{
    /// <summary>False while the access token or phone number id (section <c>WhatsApp</c>) is missing.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Sends the payment request template to <paramref name="phoneNumber"/> (E.164, e.g. +31612345678) with
    /// <paramref name="bodyParameters"/> for its {{1}}, {{2}}, ... placeholders. Never throws for an API error:
    /// the result says what went wrong, in Dutch, for the admin.
    /// </summary>
    Task<WhatsAppSendResult> SendPaymentRequestAsync(string phoneNumber, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default);
}

/// <summary>What happened to one message: accepted by Meta, or refused and why.</summary>
/// <param name="Success">Meta accepted the message (not yet that it was delivered).</param>
/// <param name="MessageId">WhatsApp's message id (wamid...) when Meta accepted the message.</param>
/// <param name="Error">Why it wasn't sent, in Dutch.</param>
public sealed record WhatsAppSendResult(bool Success, string? MessageId = null, string? Error = null)
{
    public static WhatsAppSendResult Sent(string? messageId) => new(true, messageId);
    public static WhatsAppSendResult Failed(string error) => new(false, Error: error);
}
