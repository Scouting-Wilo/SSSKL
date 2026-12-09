namespace SSSKL.Contracts.Dto.Api;

/// <summary>A place found by the location search of the event form.</summary>
/// <param name="Name">What the place is called ("Scoutinggebouw De Wilo"), or its street address.</param>
/// <param name="Address">The rest of the address ("Hoofdstraat 1, Utrecht, Nederland"); null when there's nothing to add.</param>
public sealed record PlaceDto(string Name, string? Address, double Latitude, double Longitude);
