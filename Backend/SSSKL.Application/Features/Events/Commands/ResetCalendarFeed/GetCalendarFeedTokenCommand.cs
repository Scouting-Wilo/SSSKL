using Mediator;

namespace SSSKL.Application.Features.Events.Commands.ResetCalendarFeed;

/// <summary>
/// Returns the user's calendar feed token, creating one when they have none. With <paramref name="Reset"/> a new token
/// replaces the old one, so a feed URL that leaked stops working.
/// </summary>
public sealed record GetCalendarFeedTokenCommand(string UserId, bool Reset = false) : IRequest<string>;
