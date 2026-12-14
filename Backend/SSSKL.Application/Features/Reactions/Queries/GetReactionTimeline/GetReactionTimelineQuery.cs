using Mediator;
using SSSKL.Contracts.Dto;

namespace SSSKL.Application.Features.Reactions.Queries.GetReactionTimeline;

/// <summary>The newest reactions, for the timeline.</summary>
/// <param name="UserId">The reader: the timeline leaves out reactions under events and quotes they may not see.</param>
public sealed record GetReactionTimelineQuery(int Skip, int Take, string? UserId = null) : IRequest<IReadOnlyList<ReactionDto>>;
