using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;

namespace SSSKL.Application.Features.Events.Commands.DeleteEvent;

internal sealed class DeleteEventHandler(
    IEventRepository eventRepository,
    IEventNotifier eventNotifier,
    IUserNotifier userNotifier,
    TimeProvider timeProvider,
    ILogger<DeleteEventHandler> logger) : IRequestHandler<DeleteEventCommand>
{
    public async ValueTask<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetExisting(request.Id);
        EventAccess.EnsureCanDelete(e, request.UserId, request.IsAdmin);

        await eventRepository.Delete(request.Id);
        await eventNotifier.NotifyEventChangedAsync();

        // Deleting an event that hasn't ended calls it off: tell those who were coming.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        if (e.EndDateTime > now)
        {
            try
            {
                await EventNotifications.NotifyCancelledAsync(e, request.UserId, userNotifier, now);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Notifying members about cancelled event {EventId} failed", e.Id);
            }
        }

        return Unit.Value;
    }
}
