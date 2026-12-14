using Mediator;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Services;

namespace SSSKL.Application.Features.Events.Queries.SearchPlaces;

internal sealed class SearchPlacesHandler(IPlaceSearch placeSearch)
    : IRequestHandler<SearchPlacesQuery, IReadOnlyList<PlaceDto>>
{
    /// <summary>Shorter queries match too much to be useful (and cost a call per keystroke).</summary>
    public const int MinQueryLength = 3;

    /// <summary>Longer queries are cut: nobody types an address that long.</summary>
    public const int MaxQueryLength = 200;

    public const int Limit = 6;

    public async ValueTask<IReadOnlyList<PlaceDto>> Handle(SearchPlacesQuery request, CancellationToken cancellationToken)
    {
        var query = request.Query?.Trim() ?? "";
        if (query.Length < MinQueryLength)
        {
            return [];
        }
        if (query.Length > MaxQueryLength)
        {
            query = query[..MaxQueryLength];
        }
        return await placeSearch.SearchAsync(query, Limit, cancellationToken);
    }
}
