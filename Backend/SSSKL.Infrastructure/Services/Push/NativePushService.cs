using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Contracts.Telemetry;

namespace SSSKL.Infrastructure.Services.Push;

internal sealed partial class NativePushService(
    IDevicePushTokenRepository tokenRepository,
    IEnumerable<IPlatformPushSender> senders,
    ILogger<NativePushService> logger) : INativePushService
{
    public async Task SendNotificationAsync(string userId, string title, string message, string? url = null)
    {
        try
        {
            var tokens = await tokenRepository.GetForUser(userId);
            if (tokens.Count == 0) return;

            var push = new NativePushMessage(title, message, url);
            var invalid = new List<string>();

            foreach (var sender in senders)
            {
                var platformTokens = tokens.Where(t => t.Platform == sender.Platform).Select(t => t.Token).ToList();
                if (platformTokens.Count == 0) continue;

                var channel = sender.Platform.ToString().ToLowerInvariant();
                if (!sender.IsConfigured)
                {
                    SssklTelemetry.RecordPush("not_configured", channel, platformTokens.Count);
                    continue;
                }

                try
                {
                    var rejected = await sender.SendAsync(platformTokens, push);
                    invalid.AddRange(rejected);
                    SssklTelemetry.RecordPush("success", channel, platformTokens.Count - rejected.Count);
                    if (rejected.Count > 0) SssklTelemetry.RecordPush("expired", channel, rejected.Count);
                }
                catch (Exception ex)
                {
                    SssklTelemetry.RecordPush("failed", channel, platformTokens.Count);
                    logger.LogError(ex, "Sending {Platform} push to user {UserId} failed", sender.Platform, userId);
                }
            }

            if (invalid.Count > 0)
            {
                LogRemovingTokens(logger, invalid.Count, userId);
                await tokenRepository.DeleteTokens(invalid);
            }
        }
        catch (Exception ex)
        {
            // Push is a side effect: never fail the action that caused it.
            SssklTelemetry.RecordPush("failed", "native");
            logger.LogError(ex, "Sending native push to user {UserId} failed", userId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removing {Count} invalid device push tokens of user {UserId}")]
    private static partial void LogRemovingTokens(ILogger logger, int count, string userId);
}
