using Mediator;
using SSSKL.Application.Features.Events.Photos;
using SSSKL.Contracts.Agents;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;

namespace SSSKL.Application.Features.Events.Commands.DeleteEvent;

internal sealed class DeleteEventHandler(
    IEventRepository eventRepository,
    IEventNotifier eventNotifier,
    IEventPhotoRepository photoRepository,
    IBlobStorageAgent blobs,
    IUserNotifier userNotifier,
    TimeProvider timeProvider,
    ILogger<DeleteEventHandler> logger) : IRequestHandler<DeleteEventCommand>
{
    public async ValueTask<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetExisting(request.Id);
        EventAccess.EnsureCanDelete(e, request.UserId, request.IsAdmin);

        // The photo rows go with the event; their files are deleted here.
        var photos = await photoRepository.GetForEvent(request.Id);
        await eventRepository.Delete(request.Id);
        foreach (var photo in photos)
        {
            await EventPhotoAccess.DeleteBlobs(blobs, photo);
        }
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
