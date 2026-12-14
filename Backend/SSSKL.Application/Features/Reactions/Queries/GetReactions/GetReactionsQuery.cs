using Mediator;
using SSSKL.Contracts.Dto;

namespace SSSKL.Application.Features.Reactions.Queries.GetReactions;

/// <summary>Top-level reactions on a target, each with its replies (two levels deep) flattened under it.</summary>
/// <param name="UserId">The reader; null when signed out. Reactions under something they may not see are empty.</param>
public sealed record GetReactionsQuery(Guid TargetId, string TargetType, string? UserId = null) : IRequest<IReadOnlyList<ReactionDto>>;
