using System.Threading.Channels;
using SSSKL.Contracts.Services;

namespace SSSKL.Web.Services;

/// <summary>
/// Queues pushes and sends them after the request, one job at a time. Web push and APNs/FCM take a few hundred
/// milliseconds per device, which used to hold up the response: an order on the kiosk for five members waited
/// for five pushes. The notification itself is stored before the job is queued, so only the push is late.
/// On shutdown the queue is drained for as long as the host allows; a job left over then is lost.
/// Off in the test environments and with <c>Push:Background=false</c> (then <see cref="IPushDispatcher"/> sends inline).
/// </summary>
public sealed partial class BackgroundPushDispatcher(
    IServiceScopeFactory scopeFactory,
    ILogger<BackgroundPushDispatcher> logger) : BackgroundService, IPushDispatcher
{
    private readonly Channel<PushJob> _queue = Channel.CreateUnbounded<PushJob>(new UnboundedChannelOptions { SingleReader = true });

    public Task DispatchAsync(IReadOnlyCollection<string> userIds, string title, string message, string? linkUri)
    {
        if (userIds.Count == 0) return Task.CompletedTask;
        if (!_queue.Writer.TryWrite(new PushJob(userIds.ToList(), title, message, linkUri)))
        {
            LogQueueClosed(logger, userIds.Count);
        }
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Stop taking jobs on shutdown, then send what is still queued.
        await using var registration = stoppingToken.Register(() => _queue.Writer.TryComplete());
        await foreach (var job in _queue.Reader.ReadAllAsync(CancellationToken.None))
        {
            await SendAsync(job);
        }
    }

    internal async Task SendAsync(PushJob job)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var webPush = scope.ServiceProvider.GetRequiredService<IWebPushService>();
        var nativePush = scope.ServiceProvider.GetRequiredService<INativePushService>();
        foreach (var userId in job.UserIds)
        {
            // One user's failure must not stop the others.
            try
            {
                await webPush.SendNotificationAsync(userId, job.Title, job.Message, job.LinkUri);
                await nativePush.SendNotificationAsync(userId, job.Title, job.Message, job.LinkUri);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LogPushFailed(logger, ex, userId);
            }
        }
    }

    internal sealed record PushJob(IReadOnlyList<string> UserIds, string Title, string Message, string? LinkUri);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending push notification to user {UserId} failed in the background")]
    private static partial void LogPushFailed(ILogger logger, Exception exception, string userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push queue closed, {UserCount} pushes not sent")]
    private static partial void LogQueueClosed(ILogger logger, int userCount);
}
