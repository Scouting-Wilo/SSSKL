using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Search.Queries.Search;

/// <summary>The site search: members, events, quotes and products matching <paramref name="Query"/>, as far as the user may see them.</summary>
/// <param name="Take">Results per group, clamped to 1..<see cref="SearchHandler.MaxTake"/>.</param>
public sealed record SearchQuery(string? Query, int Take, string UserId) : IRequest<SearchResultsDto>;
