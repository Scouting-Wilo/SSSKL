using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SSSKL.Contracts.Services;

namespace SSSKL.Infrastructure.Services.WhatsApp;

/// <summary>
/// Sends template messages with the WhatsApp Business Cloud API: <c>POST graph.facebook.com/{version}/{phone number id}/messages</c>.
/// Meta answering 200 means it accepted the message, not that it was delivered.
/// </summary>
public sealed class WhatsAppCloudSender(
    HttpClient httpClient,
    IOptions<WhatsAppOptions> options,
    ILogger<WhatsAppCloudSender> logger) : IWhatsAppSender
{
    public const string GraphBaseUrl = "https://graph.facebook.com";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private WhatsAppOptions Settings => options.Value;

    public bool IsConfigured => Settings.IsConfigured;

    public async Task<WhatsAppSendResult> SendPaymentRequestAsync(string phoneNumber, IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default)
    {
        var settings = Settings;
        if (!settings.IsConfigured) return WhatsAppSendResult.Failed("WhatsApp is nog niet ingesteld op de server.");

        var payload = new SendMessageRequest(
            To: phoneNumber.TrimStart('+'),
            Template: new TemplatePayload(
                settings.PaymentRequestTemplate,
                new LanguagePayload(settings.TemplateLanguage),
                [new ComponentPayload("body", bodyParameters.Select(p => new ParameterPayload("text", Clean(p))).ToList())]));

        var url = $"{GraphBaseUrl}/{Uri.EscapeDataString(settings.GraphApiVersion)}/{Uri.EscapeDataString(settings.PhoneNumberId!)}/messages";
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, url);
            message.Content = JsonContent.Create(payload, options: JsonOptions);
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.AccessToken);

            using var response = await httpClient.SendAsync(message, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var sent = await response.Content.ReadFromJsonAsync<SendMessageResponse>(JsonOptions, cancellationToken);
                return WhatsAppSendResult.Sent(sent?.Messages?.FirstOrDefault()?.Id);
            }

            var error = await ReadErrorAsync(response, cancellationToken);
            logger.LogWarning("WhatsApp refused a payment request: HTTP {StatusCode}, code {ErrorCode}: {ErrorMessage}",
                (int)response.StatusCode, error?.Code, error?.Message);
            return WhatsAppSendResult.Failed(Describe(error));
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Sending a WhatsApp payment request failed");
            return WhatsAppSendResult.Failed("WhatsApp was niet bereikbaar. Controleer in WhatsApp of het bericht toch is aangekomen voordat je het opnieuw stuurt.");
        }
    }

    /// <summary>Template parameters may not contain line breaks, tabs or more than four spaces in a row.</summary>
    internal static string Clean(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The admin's explanation for Meta's error codes ("WhatsApp Cloud API error codes" in Meta's docs).</summary>
    internal static string Describe(GraphError? error) => error?.Code switch
    {
        190 => "Het WhatsApp-toegangstoken is verlopen of ongeldig. Stel een nieuw token in op de server.",
        131026 => "Dit nummer is niet bereikbaar via WhatsApp.",
        131030 => "Dit nummer staat niet op de lijst met toegestane testnummers.",
        131049 => "WhatsApp heeft het bericht tegengehouden om spam te voorkomen. Probeer het later opnieuw.",
        131056 => "Te veel berichten naar dit nummer in korte tijd. Probeer het later opnieuw.",
        130429 or 131048 or 80007 => "WhatsApp verstuurt nu te veel berichten. Probeer het later opnieuw.",
        132000 => "Het aantal gegevens klopt niet met de WhatsApp-template (verwacht: voornaam, bedrag, saldo).",
        132001 => "De WhatsApp-template bestaat niet of is nog niet goedgekeurd.",
        132015 or 132016 => "De WhatsApp-template is gepauzeerd of uitgeschakeld door WhatsApp.",
        null => "WhatsApp heeft het bericht geweigerd.",
        var code => $"WhatsApp heeft het bericht geweigerd (code {code})."
    };

    private static async Task<GraphError?> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return (await response.Content.ReadFromJsonAsync<GraphErrorResponse>(JsonOptions, cancellationToken))?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record SendMessageRequest(
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("template")] TemplatePayload Template)
    {
        [JsonPropertyName("messaging_product")] public string MessagingProduct => "whatsapp";
        [JsonPropertyName("recipient_type")] public string RecipientType => "individual";
        [JsonPropertyName("type")] public string Type => "template";
    }

    private sealed record TemplatePayload(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("language")] LanguagePayload Language,
        [property: JsonPropertyName("components")] IReadOnlyList<ComponentPayload> Components);

    private sealed record LanguagePayload([property: JsonPropertyName("code")] string Code);

    private sealed record ComponentPayload(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("parameters")] IReadOnlyList<ParameterPayload> Parameters);

    private sealed record ParameterPayload(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("text")] string Text);

    private sealed record SendMessageResponse([property: JsonPropertyName("messages")] IReadOnlyList<SentMessage>? Messages);

    private sealed record SentMessage([property: JsonPropertyName("id")] string? Id);

    private sealed record GraphErrorResponse([property: JsonPropertyName("error")] GraphError? Error);

    internal sealed record GraphError(
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("code")] int? Code);
}
