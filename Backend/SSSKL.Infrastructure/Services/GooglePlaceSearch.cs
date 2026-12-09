using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Services;

namespace SSSKL.Infrastructure.Services;

/// <summary>Settings of the place search (section <c>Places</c>).</summary>
public sealed class PlaceSearchOptions
{
    public const string SectionName = "Places";

    /// <summary>
    /// A server-side Google key with Places API (New) enabled (App Service setting <c>Places__GoogleApiKey</c>).
    /// Not the site's browser key (<c>GoogleMapsApiKey</c>), which is restricted to the site's referrer. Without
    /// it the search finds nothing, and the form only takes a typed location name.
    /// </summary>
    public string? GoogleApiKey { get; set; }

    /// <summary>Results near this point rank higher: the middle of the Netherlands.</summary>
    public double BiasLatitude { get; set; } = 52.2;

    public double BiasLongitude { get; set; } = 5.3;

    /// <summary>The bias circle's radius in metres (50 km is the most Google takes).</summary>
    public double BiasRadiusMeters { get; set; } = 50_000;
}

/// <summary>
/// Place search through Google Places API (New) Text Search: one call per search that returns names, addresses
/// and coordinates. Answers are cached for a day (people retype the same names). Failures return no places, so
/// the form still works with a typed name.
/// </summary>
public sealed class GooglePlaceSearch(
    HttpClient httpClient,
    IMemoryCache cache,
    IOptions<PlaceSearchOptions> options,
    ILogger<GooglePlaceSearch> logger) : IPlaceSearch
{
    public const string TextSearchUrl = "https://places.googleapis.com/v1/places:searchText";

    // Only what the form shows: the fields decide the price (Text Search Pro).
    private const string FieldMask = "places.displayName,places.formattedAddress,places.location";

    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(1);

    public async Task<IReadOnlyList<PlaceDto>> SearchAsync(string query, int limit, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.GoogleApiKey))
        {
            logger.LogWarning("Place search skipped: Places:GoogleApiKey is not set");
            return [];
        }

        var key = $"places:{limit}:{query.ToLowerInvariant()}";
        if (cache.TryGetValue(key, out IReadOnlyList<PlaceDto>? cached) && cached is not null)
        {
            return cached;
        }

        var body = new TextSearchRequest(
            query,
            "nl",
            "nl",
            limit,
            new LocationBias(new Circle(new LatLng(settings.BiasLatitude, settings.BiasLongitude), settings.BiasRadiusMeters)));
        using var request = new HttpRequestMessage(HttpMethod.Post, TextSearchUrl)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("X-Goog-Api-Key", settings.GoogleApiKey);
        request.Headers.Add("X-Goog-FieldMask", FieldMask);
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // 403: the key lacks Places API (New) or is restricted to another API/referrer.
                logger.LogWarning("Place search returned HTTP {StatusCode}", (int)response.StatusCode);
                return [];
            }
            var result = await response.Content.ReadFromJsonAsync<TextSearchResponse>(cancellationToken);
            var places = ToPlaces(result);
            cache.Set(key, places, CacheDuration);
            return places;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Place search failed");
            return [];
        }
    }

    internal static IReadOnlyList<PlaceDto> ToPlaces(TextSearchResponse? response)
    {
        var places = new List<PlaceDto>();
        foreach (var place in response?.Places ?? [])
        {
            var name = place.DisplayName?.Text?.Trim();
            if (place.Location is not { } location || string.IsNullOrEmpty(name))
            {
                continue;
            }
            var address = place.FormattedAddress?.Trim();
            // An address search returns the address as its name too.
            var dto = new PlaceDto(name, string.IsNullOrEmpty(address) || string.Equals(address, name, StringComparison.OrdinalIgnoreCase) ? null : address,
                location.Latitude, location.Longitude);
            if (!places.Contains(dto))
            {
                places.Add(dto);
            }
        }
        return places;
    }

    internal sealed record TextSearchRequest(
        [property: JsonPropertyName("textQuery")] string TextQuery,
        [property: JsonPropertyName("languageCode")] string LanguageCode,
        [property: JsonPropertyName("regionCode")] string RegionCode,
        [property: JsonPropertyName("pageSize")] int PageSize,
        [property: JsonPropertyName("locationBias")] LocationBias LocationBias);

    internal sealed record LocationBias([property: JsonPropertyName("circle")] Circle Circle);

    internal sealed record Circle(
        [property: JsonPropertyName("center")] LatLng Center,
        [property: JsonPropertyName("radius")] double Radius);

    internal sealed record LatLng(
        [property: JsonPropertyName("latitude")] double Latitude,
        [property: JsonPropertyName("longitude")] double Longitude);

    internal sealed record TextSearchResponse([property: JsonPropertyName("places")] IReadOnlyList<GooglePlace>? Places);

    internal sealed record GooglePlace(
        [property: JsonPropertyName("displayName")] LocalizedText? DisplayName,
        [property: JsonPropertyName("formattedAddress")] string? FormattedAddress,
        [property: JsonPropertyName("location")] LatLng? Location);

    internal sealed record LocalizedText([property: JsonPropertyName("text")] string? Text);
}
