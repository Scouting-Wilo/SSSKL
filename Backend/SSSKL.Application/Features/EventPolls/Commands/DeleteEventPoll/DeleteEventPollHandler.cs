using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.EventPolls.Commands.DeleteEventPoll;

internal sealed class DeleteEventPollHandler(IEventPollRepository pollRepository, IUserRoleProvider roleProvider)
    : IRequestHandler<DeleteEventPollCommand>
{
    public async ValueTask<Unit> Handle(DeleteEventPollCommand request, CancellationToken cancellationToken)
    {
        var (poll, isAdmin) = await EventPollAccess.GetVisible(pollRepository, roleProvider, request.Id, request.UserId);
        EventPollAccess.EnsureCanManage(poll, request.UserId, isAdmin, "delete");
        await pollRepository.Delete(poll.Id);

        return Unit.Value;
    }
}
