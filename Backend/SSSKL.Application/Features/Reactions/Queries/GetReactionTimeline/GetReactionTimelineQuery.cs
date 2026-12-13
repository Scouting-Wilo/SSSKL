using MediatR;
using SSSKL.Contracts.Dto;

namespace SSSKL.Application.Features.Reactions.Queries.GetReactionTimeline;

/// <param name="UserId">The reader: the timeline leaves out reactions under events and quotes they may not see.</param>
public sealed record GetReactionTimelineQuery(int Skip, int Take, string? UserId = null) : IRequest<IReadOnlyList<ReactionDto>>;
