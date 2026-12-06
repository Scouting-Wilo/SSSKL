using MediatR;

namespace SSSKL.Application.Features.Events.Queries.GetEventCalendar;

/// <summary>One event as an iCalendar document, for "add to calendar".</summary>
/// <param name="WebsiteUrl">The SPA's origin, for the event's link.</param>
public sealed record GetEventCalendarQuery(Guid Id, string? WebsiteUrl) : IRequest<string>;
