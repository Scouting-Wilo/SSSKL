using Mediator;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Features.Events.Queries.SearchPlaces;

/// <summary>Places for the event form's location search.</summary>
public sealed record SearchPlacesQuery(string? Query) : IRequest<IReadOnlyList<PlaceDto>>;
