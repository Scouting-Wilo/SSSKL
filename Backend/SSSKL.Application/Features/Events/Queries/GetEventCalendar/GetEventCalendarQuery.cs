using Mediator;

namespace SSSKL.Application.Features.Events.Queries.GetEventCalendar;

/// <summary>One event as an iCalendar document, for "add to calendar".</summary>
/// <param name="WebsiteUrl">The SPA's origin, for the event's link.</param>
/// <param name="UserId">The signed-in user, if any: role-restricted events are only for their roles.</param>
public sealed record GetEventCalendarQuery(Guid Id, string? WebsiteUrl, string? UserId = null) : IRequest<string>;
