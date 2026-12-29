using SSSKL.Contracts.Services;

namespace SSSKL.Web.Services;

/// <summary>
/// Sends pushes after the response through <see cref="BackgroundWorkQueue"/>: an order on the kiosk for five members
/// used to wait for five pushes, a few hundred milliseconds each. The notification itself is stored before the push
/// is queued, so only the push is late. One user's failure doesn't stop the others.
/// </summary>
public sealed partial class BackgroundPushDispatcher(
    BackgroundWorkQueue queue,
    ILogger<BackgroundPushDispatcher> logger) : IPushDispatcher
{
    public Task DispatchAsync(IReadOnlyCollection<string> userIds, string title, string message, string? linkUri)
    {
        if (userIds.Count == 0) return Task.CompletedTask;
        var users = userIds.ToList();
        queue.TryEnqueue("push", services => SendAsync(services, users, title, message, linkUri));
        return Task.CompletedTask;
    }

    internal async Task SendAsync(IServiceProvider services, IReadOnlyList<string> userIds, string title, string message, string? linkUri)
    {
        var webPush = services.GetRequiredService<IWebPushService>();
        var nativePush = services.GetRequiredService<INativePushService>();
        foreach (var userId in userIds)
        {
            try
            {
                await webPush.SendNotificationAsync(userId, title, message, linkUri);
                await nativePush.SendNotificationAsync(userId, title, message, linkUri);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LogPushFailed(logger, ex, userId);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending push notification to user {UserId} failed in the background")]
    private static partial void LogPushFailed(ILogger logger, Exception exception, string userId);
}
