using Mediator;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;

namespace SSSKL.Application.Features.Events.Commands.DeleteEvent;

internal sealed class DeleteEventHandler(IEventRepository eventRepository, IEventNotifier eventNotifier)
    : IRequestHandler<DeleteEventCommand>
{
    public async ValueTask<Unit> Handle(DeleteEventCommand request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetExisting(request.Id);
        EventAccess.EnsureCanDelete(e, request.UserId, request.IsAdmin);

        await eventRepository.Delete(request.Id);
        await eventNotifier.NotifyEventChangedAsync();

        return Unit.Value;
    }
}
