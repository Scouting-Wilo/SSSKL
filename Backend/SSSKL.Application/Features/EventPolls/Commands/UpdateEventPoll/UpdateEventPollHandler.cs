using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.EventPolls.Commands.UpdateEventPoll;

internal sealed class UpdateEventPollHandler(
    IEventPollRepository pollRepository,
    IRoleRepository roleRepository,
    IUserRoleProvider roleProvider,
    TimeProvider timeProvider) : IRequestHandler<UpdateEventPollCommand, EventPollDto>
{
    public async ValueTask<EventPollDto> Handle(UpdateEventPollCommand request, CancellationToken cancellationToken)
    {
        var (poll, isAdmin) = await EventPollAccess.GetVisible(pollRepository, roleProvider, request.Id, request.UserId);
        EventPollAccess.EnsureCanManage(poll, request.UserId, isAdmin, "edit");
        if (poll.IsClosed)
            throw new ConflictException("Deze peiling is al gesloten.");

        var oldDeadline = poll.Deadline;
        EventPollAccess.ApplyDetails(poll, request.Poll);
        EventPollAccess.ApplyOptions(poll, request.Poll.Options);
        await EventPollAccess.ApplyRequiredRoles(roleRepository, poll, request.Poll.RequiredRoles);
        if (poll.Deadline != oldDeadline)
        {
            // A new deadline gets its own reminder.
            poll.ReminderSentOn = null;
        }

        await pollRepository.Update(poll);

        var updated = await pollRepository.GetExisting(poll.Id);
        return updated.ToDto(request.UserId, isAdmin, timeProvider.GetUtcNow().UtcDateTime);
    }
}
