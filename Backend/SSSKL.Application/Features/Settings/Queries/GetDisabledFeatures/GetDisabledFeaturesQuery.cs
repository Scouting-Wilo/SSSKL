using Mediator;

namespace SSSKL.Application.Features.Settings.Queries.GetDisabledFeatures;

/// <summary>The features admins switched off (<see cref="Domain.Constants.AppFeatures"/>), in their fixed order.</summary>
public sealed record GetDisabledFeaturesQuery : IRequest<IReadOnlyList<string>>;
