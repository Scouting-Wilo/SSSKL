using Mediator;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;

namespace SSSKL.Application.Features.Events.Commands.UpdateEvent;

internal sealed class UpdateEventHandler(
    IEventRepository eventRepository,
    IRoleRepository roleRepository,
    IApplicationUserRepository userRepository,
    IEventNotifier eventNotifier) : IRequestHandler<UpdateEventCommand>
{
    public async ValueTask<Unit> Handle(UpdateEventCommand request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetExisting(request.Id);
        EventAccess.EnsureCanManage(e, request.UserId, request.IsAdmin, "update");

        EventAccess.ApplyDetails(e, request.Event);
        await EventAccess.ApplyRequiredRoles(roleRepository, e, request.Event.RequiredRoles);
        await EventAccess.ApplyOrganisers(userRepository, e, request.Event.OrganiserIds);

        await eventRepository.Update(e);
        await eventNotifier.NotifyEventChangedAsync();

        return Unit.Value;
    }
}
