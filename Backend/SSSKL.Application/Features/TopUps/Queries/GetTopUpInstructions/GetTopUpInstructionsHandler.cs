using System.Net;
using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.TopUps.Queries.GetTopUpInstructions;

internal sealed class GetTopUpInstructionsHandler(IGlobalSettingRepository settings)
    : IRequestHandler<GetTopUpInstructionsQuery, TopUpInstructionsDto>
{
    public async ValueTask<TopUpInstructionsDto> Handle(GetTopUpInstructionsQuery request, CancellationToken cancellationToken)
    {
        var text = await Read(GlobalSettingsKeys.TopUpInstructions);
        var iban = await Read(GlobalSettingsKeys.TopUpIban);
        var accountName = await Read(GlobalSettingsKeys.TopUpAccountName);
        var link = SafeLink(await Read(GlobalSettingsKeys.TopUpPaymentLink));
        var showQr = string.Equals(await Read(GlobalSettingsKeys.TopUpShowQr), "true", StringComparison.OrdinalIgnoreCase);

        return new TopUpInstructionsDto
        {
            Configured = text is not null || iban is not null || link is not null,
            Text = text,
            Iban = iban is null ? null : FormatIban(iban),
            AccountName = accountName,
            PaymentLink = link,
            ShowQr = showQr && link is not null
        };
    }

    /// <summary>
    /// The setting as plain text, or null when empty. Settings are stored HTML-sanitized, which encodes characters
    /// such as &amp;; the clients show these as text, so decode them again.
    /// </summary>
    private async Task<string?> Read(string key)
    {
        var value = (await settings.GetByKey(key))?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : WebUtility.HtmlDecode(value).Trim();
    }

    /// <summary>Only absolute https links: anything else (javascript:, http:) is left out.</summary>
    internal static string? SafeLink(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri : null;

    /// <summary>"nl91abna0417164300" gives "NL91 ABNA 0417 1643 00": groups of four, upper case.</summary>
    internal static string FormatIban(string value)
    {
        var compact = new string(value.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        return string.Join(' ', compact.Chunk(4).Select(c => new string(c)));
    }
}
