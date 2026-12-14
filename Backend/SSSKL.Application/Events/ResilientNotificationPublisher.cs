using Mediator;
using SSSKL.Contracts.Telemetry;

namespace SSSKL.Application.Events;

/// <summary>
/// Runs every notification handler in turn. Domain events are published after the triggering change is
/// committed, so a failing handler (achievements, stats) must not turn an already-saved order or top-up
/// into an error response or stop the other handlers.
/// </summary>
public sealed class ResilientNotificationPublisher(ILogger<ResilientNotificationPublisher> logger) : INotificationPublisher
{
    public async ValueTask Publish<TNotification>(
        NotificationHandlers<TNotification> handlers,
        TNotification notification,
        CancellationToken cancellationToken)
        where TNotification : INotification
    {
        foreach (var handler in handlers)
        {
            try
            {
                await handler.Handle(notification, cancellationToken);
            }
            catch (Exception ex)
            {
                var handlerName = handler.GetType().Name;
                SssklTelemetry.RecordSideEffectFailure(handlerName);
                logger.LogError(ex, "Domain event handler {Handler} failed for {Event}",
                    handlerName, notification.GetType().Name);
            }
        }
    }
}
