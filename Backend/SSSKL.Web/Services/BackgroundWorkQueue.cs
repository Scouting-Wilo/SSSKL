using System.Threading.Channels;

namespace SSSKL.Web.Services;

/// <summary>
/// Runs slow outgoing calls (pushes, admin alert emails) after the request, one at a time, each in its own scope.
/// Push services and SMTP take hundreds of milliseconds per message, which used to hold up the response. On shutdown
/// the queue stops taking work and runs what is left while the host allows; work left over then is lost.
/// Off in the test environments and with <c>Push:Background=false</c> (see Program.cs).
/// </summary>
public sealed partial class BackgroundWorkQueue(
    IServiceScopeFactory scopeFactory,
    ILogger<BackgroundWorkQueue> logger) : BackgroundService
{
    private readonly Channel<WorkItem> _queue = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Queues the work; false (and logged) when the queue has closed because the API is shutting down.</summary>
    public bool TryEnqueue(string name, Func<IServiceProvider, Task> work)
    {
        if (_queue.Writer.TryWrite(new WorkItem(name, work))) return true;
        LogQueueClosed(logger, name);
        return false;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var registration = stoppingToken.Register(() => _queue.Writer.TryComplete());
        await foreach (var item in _queue.Reader.ReadAllAsync(CancellationToken.None))
        {
            await RunAsync(item);
        }
    }

    private async Task RunAsync(WorkItem item)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await item.Work(scope.ServiceProvider);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogWorkFailed(logger, ex, item.Name);
        }
    }

    private sealed record WorkItem(string Name, Func<IServiceProvider, Task> Work);

    [LoggerMessage(Level = LogLevel.Error, Message = "Background work {WorkName} failed")]
    private static partial void LogWorkFailed(ILogger logger, Exception exception, string workName);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Background queue closed, {WorkName} not sent")]
    private static partial void LogQueueClosed(ILogger logger, string workName);
}
