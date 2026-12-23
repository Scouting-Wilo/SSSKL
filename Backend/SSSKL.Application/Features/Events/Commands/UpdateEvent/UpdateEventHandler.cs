using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;

namespace SSSKL.Application.Features.Events.Commands.UpdateEvent;

internal sealed class UpdateEventHandler(
    IEventRepository eventRepository,
    IRoleRepository roleRepository,
    IApplicationUserRepository userRepository,
    IEventNotifier eventNotifier,
    IUserNotifier userNotifier,
    TimeProvider timeProvider,
    ILogger<UpdateEventHandler> logger) : IRequestHandler<UpdateEventCommand>
{
    public async ValueTask<Unit> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetExisting(request.Id);
        EventAccess.EnsureCanManage(e, request.UserId, request.IsAdmin, "update");

        var startBefore = e.StartDateTime;
        var placeBefore = e.LocationName?.Trim() ?? "";

        EventAccess.ApplyDetails(e, request.Event);
        await EventAccess.ApplyRequiredRoles(roleRepository, e, request.Event.RequiredRoles);
        await EventAccess.ApplyOrganisers(userRepository, e, request.Event.OrganiserIds);

        await eventRepository.Update(e);
        await eventNotifier.NotifyEventChangedAsync();

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var moved = e.StartDateTime != startBefore || !string.Equals(e.LocationName?.Trim() ?? "", placeBefore, StringComparison.Ordinal);
        if (moved && e.EndDateTime > now)
        {
            try
            {
                await EventNotifications.NotifyChangedAsync(e, request.UserId, userNotifier, now);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Notifying members about changed event {EventId} failed", e.Id);
            }
        }

        return Unit.Value;
    }
}
