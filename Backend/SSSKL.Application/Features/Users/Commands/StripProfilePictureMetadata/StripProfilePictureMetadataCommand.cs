using Mediator;

namespace SSSKL.Application.Features.Users.Commands.StripProfilePictureMetadata;

/// <summary>
/// One-off: re-encodes the profile pictures stored before uploads dropped their metadata, so no stored picture keeps
/// the EXIF (GPS location) of the photo it was made from. Does nothing once
/// <see cref="SSSKL.Domain.Constants.GlobalSettingsKeys.ProfilePictureMetadataStrippedOn"/> is set. Returns how many
/// pictures it re-encoded.
/// </summary>
public sealed record StripProfilePictureMetadataCommand(DateTime NowUtc) : IRequest<int>;
