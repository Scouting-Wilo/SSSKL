using Mediator;

namespace SSSKL.Application.Features.Users.Queries.GetFeatureTourPending;

/// <summary>
/// Whether the user still has to see the "Ontdek SSSKL" page: never seen, or seen before an admin last reset it.
/// </summary>
public sealed record GetFeatureTourPendingQuery(string UserId) : IRequest<bool>;
