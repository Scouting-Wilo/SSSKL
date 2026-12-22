namespace SSSKL.Infrastructure.Services.WhatsApp;

/// <summary>
/// The WhatsApp Business Cloud API (section <c>WhatsApp</c>; setup in docs/whatsapp.md). Without an access token and
/// phone number id nothing is sent and the admin page says WhatsApp isn't set up.
/// </summary>
public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    /// <summary>A permanent system user token with <c>whatsapp_business_messaging</c> (App Service setting <c>WhatsApp__AccessToken</c>).</summary>
    public string? AccessToken { get; set; }

    /// <summary>The id of the club's WhatsApp Business phone number (not the number itself), from WhatsApp Manager.</summary>
    public string? PhoneNumberId { get; set; }

    /// <summary>The approved template for payment requests; its body has {{1}} first name, {{2}} amount, {{3}} saldo.</summary>
    public string PaymentRequestTemplate { get; set; } = "betaalverzoek";

    /// <summary>The template's language code as approved in WhatsApp Manager.</summary>
    public string TemplateLanguage { get; set; } = "nl";

    /// <summary>The Graph API version in the URL. Meta supports each version for about two years.</summary>
    public string GraphApiVersion { get; set; } = "v24.0";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(AccessToken) && !string.IsNullOrWhiteSpace(PhoneNumberId);
}
