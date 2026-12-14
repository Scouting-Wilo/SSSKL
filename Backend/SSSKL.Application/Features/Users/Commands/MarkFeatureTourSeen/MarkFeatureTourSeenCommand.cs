using Mediator;

namespace SSSKL.Application.Features.Users.Commands.MarkFeatureTourSeen;

/// <summary>Records that the signed-in user saw the "Ontdek SSSKL" page, so it no longer opens by itself.</summary>
public sealed record MarkFeatureTourSeenCommand(string UserId) : IRequest;
