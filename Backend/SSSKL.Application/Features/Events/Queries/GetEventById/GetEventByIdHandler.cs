using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Events.Queries.GetEventById;

internal sealed class GetEventByIdHandler(IEventRepository eventRepository, IUserRoleProvider roleProvider)
    : IRequestHandler<GetEventByIdQuery, EventDto>
{
    public async ValueTask<EventDto> Handle(GetEventByIdQuery request, CancellationToken cancellationToken)
    {
        // Role-restricted events answer 404 to everyone else, like they are left out of the lists
        var e = await eventRepository.GetVisible(roleProvider, request.Id, request.UserId);
        return e.ToDto(request.UserId);
    }
}
