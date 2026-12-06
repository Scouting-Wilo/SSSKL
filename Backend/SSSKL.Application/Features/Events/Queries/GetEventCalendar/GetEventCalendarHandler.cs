using MediatR;
using SSSKL.Application.Features.Events.Calendar;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Events.Queries.GetEventCalendar;

internal sealed class GetEventCalendarHandler(IEventRepository eventRepository, TimeProvider timeProvider)
    : IRequestHandler<GetEventCalendarQuery, string>
{
    public async Task<string> Handle(GetEventCalendarQuery request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetExisting(request.Id);
        return IcsCalendar.Write([e], request.WebsiteUrl, timeProvider.GetUtcNow().UtcDateTime);
    }
}
