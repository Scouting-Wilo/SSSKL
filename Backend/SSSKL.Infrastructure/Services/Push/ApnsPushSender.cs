using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Services.Push;

/// <summary>
/// iOS push straight to Apple (APNs HTTP/2 API) with a token-based (.p8) key. Singleton; the signed
/// provider token is reused for 50 minutes (Apple accepts one for up to an hour).
/// </summary>
internal sealed class ApnsPushSender(IHttpClientFactory httpClientFactory, IOptions<PushOptions> options, TimeProvider timeProvider, ILogger<ApnsPushSender> logger)
    : IPlatformPushSender
{
    internal const string HttpClientName = "apns";
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(50);

    private readonly ApnsOptions _options = options.Value.Apns;
    private readonly Lock _tokenLock = new();
    private (string Jwt, DateTimeOffset IssuedAt)? _providerToken;

    public DevicePlatform Platform => DevicePlatform.Ios;

    public bool IsConfigured => _options.IsConfigured;

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, NativePushMessage message, CancellationToken cancellationToken = default)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        var host = _options.UseSandbox ? "https://api.sandbox.push.apple.com" : "https://api.push.apple.com";
        var payload = BuildPayload(message);
        var invalid = new List<string>();

        foreach (var token in tokens)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{host}/3/device/{Uri.EscapeDataString(token)}")
            {
                Version = HttpVersion.Version20,
                VersionPolicy = HttpVersionPolicy.RequestVersionExact,
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("bearer", GetProviderToken());
            request.Headers.Add("apns-topic", _options.BundleId);
            request.Headers.Add("apns-push-type", "alert");
            request.Headers.Add("apns-priority", "10");
            request.Headers.Add("apns-expiration", timeProvider.GetUtcNow().AddDays(1).ToUnixTimeSeconds().ToString());

            using var response = await client.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode) continue;

            var reason = await ReadReason(response, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Gone || reason is "BadDeviceToken" or "Unregistered" or "DeviceTokenNotForTopic")
            {
                invalid.Add(token);
            }
            else
            {
                if (reason is "ExpiredProviderToken" or "InvalidProviderToken")
                {
                    lock (_tokenLock) _providerToken = null;
                }
                logger.LogError("APNs rejected a push. Status: {StatusCode}, Reason: {PushReason}", (int)response.StatusCode, reason ?? "Unknown");
            }
        }

        return invalid;
    }

    internal static string BuildPayload(NativePushMessage message)
    {
        var payload = new JsonObject
        {
            ["aps"] = new JsonObject
            {
                ["alert"] = new JsonObject { ["title"] = message.Title, ["body"] = message.Body },
                ["sound"] = "default"
            }
        };
        if (!string.IsNullOrEmpty(message.Url)) payload["url"] = message.Url;
        return payload.ToJsonString();
    }

    /// <summary>The ES256-signed JWT APNs wants as bearer token.</summary>
    internal string GetProviderToken()
    {
        lock (_tokenLock)
        {
            var now = timeProvider.GetUtcNow();
            if (_providerToken is { } cached && now - cached.IssuedAt < TokenLifetime)
            {
                return cached.Jwt;
            }

            var header = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { alg = "ES256", kid = _options.KeyId }));
            var claims = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { iss = _options.TeamId, iat = now.ToUnixTimeSeconds() }));
            var unsigned = $"{header}.{claims}";

            using var key = ECDsa.Create();
            key.ImportFromPem(_options.PrivateKey);
            // JWS wants the raw r||s signature, which is .NET's default (IEEE P1363) format.
            var signature = key.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256);

            var jwt = $"{unsigned}.{Base64Url(signature)}";
            _providerToken = (jwt, now);
            return jwt;
        }
    }

    private static async Task<string?> ReadReason(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body)?["reason"]?.GetValue<string>();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
