using SSSKL.Contracts.Services;

namespace SSSKL.Application.Shared;

/// <summary>Sends the pushes before returning: the test environments, and the work the background dispatcher queues.</summary>
internal sealed class InlinePushDispatcher(IWebPushService webPushService, INativePushService nativePushService) : IPushDispatcher
{
    public async Task DispatchAsync(IReadOnlyCollection<string> userIds, string title, string message, string? linkUri)
    {
        foreach (var userId in userIds)
        {
            await webPushService.SendNotificationAsync(userId, title, message, linkUri);
            await nativePushService.SendNotificationAsync(userId, title, message, linkUri);
        }
    }
}
