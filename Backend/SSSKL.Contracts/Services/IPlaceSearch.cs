using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Contracts.Services;

/// <summary>Looks places up by name or address, for the event form's location search (web and app).</summary>
public interface IPlaceSearch
{
    /// <summary>The best matches, best first; empty when nothing matched or the search service is unavailable.</summary>
    Task<IReadOnlyList<PlaceDto>> SearchAsync(string query, int limit, CancellationToken cancellationToken = default);
}
