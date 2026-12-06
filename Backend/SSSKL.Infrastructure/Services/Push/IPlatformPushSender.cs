using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Services.Push;

internal sealed record NativePushMessage(string Title, string Body, string? Url);

/// <summary>Sends to the devices of one platform.</summary>
internal interface IPlatformPushSender
{
    DevicePlatform Platform { get; }

    bool IsConfigured { get; }

    /// <summary>Sends the message to each token; returns the tokens the service rejected as no longer valid.</summary>
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, NativePushMessage message, CancellationToken cancellationToken = default);
}
