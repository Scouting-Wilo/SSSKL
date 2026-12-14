using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.EventPolls.Queries.GetEventPolls;

internal sealed class GetEventPollsHandler(
    IEventPollRepository pollRepository,
    IUserRoleProvider roleProvider,
    TimeProvider timeProvider) : IRequestHandler<GetEventPollsQuery, PaginationObject<EventPollDto>>
{
    public async ValueTask<PaginationObject<EventPollDto>> Handle(GetEventPollsQuery request, CancellationToken cancellationToken)
    {
        var skip = Math.Max(0, request.Skip);
        var take = Math.Clamp(request.Take, 1, 100);
        var (roles, isAdmin) = await EventPollAccess.GetUserAccess(roleProvider, request.UserId);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var polls = await pollRepository.GetAll(skip, take, roles, isAdmin);
        return new PaginationObject<EventPollDto>
        {
            Items = polls.Select(p => p.ToDto(request.UserId, isAdmin, now)).ToList(),
            TotalCount = await pollRepository.GetCount(roles, isAdmin)
        };
    }
}
