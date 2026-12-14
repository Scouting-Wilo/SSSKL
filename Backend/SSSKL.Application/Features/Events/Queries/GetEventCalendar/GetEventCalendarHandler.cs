using Mediator;
using SSSKL.Application.Features.Events.Calendar;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Events.Queries.GetEventCalendar;

internal sealed class GetEventCalendarHandler(IEventRepository eventRepository, IUserRoleProvider roleProvider, TimeProvider timeProvider)
    : IRequestHandler<GetEventCalendarQuery, string>
{
    public async ValueTask<string> Handle(GetEventCalendarQuery request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetVisible(roleProvider, request.Id, request.UserId);
        return IcsCalendar.Write([e], request.WebsiteUrl, timeProvider.GetUtcNow().UtcDateTime);
    }
}
