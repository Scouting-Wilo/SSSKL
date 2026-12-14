using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.EventPolls.Queries.GetEventPollById;

internal sealed class GetEventPollByIdHandler(
    IEventPollRepository pollRepository,
    IUserRoleProvider roleProvider,
    TimeProvider timeProvider) : IRequestHandler<GetEventPollByIdQuery, EventPollDto>
{
    public async ValueTask<EventPollDto> Handle(GetEventPollByIdQuery request, CancellationToken cancellationToken)
    {
        var (poll, isAdmin) = await EventPollAccess.GetVisible(pollRepository, roleProvider, request.Id, request.UserId);
        return poll.ToDto(request.UserId, isAdmin, timeProvider.GetUtcNow().UtcDateTime);
    }
}
