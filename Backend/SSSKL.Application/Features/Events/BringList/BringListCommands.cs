using Mediator;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Features.Events.BringList;

/// <summary>The event's "wie neemt wat mee" list, for someone who may see the event.</summary>
public sealed record GetBringListQuery(Guid EventId, string UserId) : IRequest<EventBringListDto>;

/// <summary>An organiser or admin adds something to bring.</summary>
public sealed record AddBringItemCommand(Guid EventId, string UserId, string Name) : IRequest<EventBringItemDto>;

/// <summary>An organiser or admin removes an item.</summary>
public sealed record DeleteBringItemCommand(Guid EventId, Guid ItemId, string UserId) : IRequest;

/// <summary>
/// A member says they bring it (<paramref name="Claim"/> true) or no longer (false). Organisers and admins can also
/// free someone else's claim.
/// </summary>
public sealed record ClaimBringItemCommand(Guid EventId, Guid ItemId, string UserId, bool Claim) : IRequest<EventBringItemDto>;
