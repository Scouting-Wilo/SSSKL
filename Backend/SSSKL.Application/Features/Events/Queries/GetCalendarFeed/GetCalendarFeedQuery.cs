using Mediator;

namespace SSSKL.Application.Features.Events.Queries.GetCalendarFeed;

/// <summary>
/// The calendar feed of the user with this feed token: the events they may see that haven't ended more than
/// <see cref="GetCalendarFeedHandler.PastDays"/> days ago, without the ones they declined. Null for an unknown token.
/// </summary>
public sealed record GetCalendarFeedQuery(string Token, string? WebsiteUrl) : IRequest<string?>;
