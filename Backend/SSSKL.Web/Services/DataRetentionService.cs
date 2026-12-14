using Mediator;
using SSSKL.Application.Features.Maintenance.Commands.ApplyRetention;
using SSSKL.Application.Features.Users.Commands.StripProfilePictureMetadata;

namespace SSSKL.Web.Services;

/// <summary>
/// Runs the data retention cleanup (<see cref="ApplyRetentionCommand"/>) a few minutes after start and then every
/// night at <see cref="RunAtUtc"/>. Running after start as well covers instances that sleep at night; the cleanup
/// only deletes what is past its retention period, so an extra run changes nothing.
/// Each run also sends the one-off <see cref="StripProfilePictureMetadataCommand"/>, which does nothing once it has
/// re-encoded every older profile picture.
/// Off in the test environments; <c>Retention:Enabled</c> turns it off elsewhere.
/// </summary>
public sealed partial class DataRetentionService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<DataRetentionService> logger) : BackgroundService
{
    internal static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(10);

    /// <summary>Time of day (UTC) of the nightly run: 04:00 or 05:00 in the Netherlands.</summary>
    internal static readonly TimeSpan RunAtUtc = TimeSpan.FromHours(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Let startup (migrations, seeding) finish first.
            await Task.Delay(StartDelay, timeProvider, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
                var now = timeProvider.GetUtcNow().UtcDateTime;
                await Task.Delay(NextRun(now) - now, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    /// <summary>The next <see cref="RunAtUtc"/> after <paramref name="nowUtc"/>.</summary>
    internal static DateTime NextRun(DateTime nowUtc)
    {
        var today = nowUtc.Date + RunAtUtc;
        return today > nowUtc ? today : today.AddDays(1);
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new ApplyRetentionCommand(timeProvider.GetUtcNow().UtcDateTime), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Any failure is logged and the next run tries again; a shutdown's cancellation goes up to ExecuteAsync.
            LogRunFailed(logger, ex);
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new StripProfilePictureMetadataCommand(timeProvider.GetUtcNow().UtcDateTime), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogCleanupFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Data retention cleanup failed")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Profile picture metadata cleanup failed")]
    private static partial void LogCleanupFailed(ILogger logger, Exception exception);
}
