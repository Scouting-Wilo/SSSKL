using Mediator;
using SSSKL.Application.Features.Blobs.Queries.GetBlobImage;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Events.Photos;

/// <summary>The event's photos, for someone who may see the event.</summary>
public sealed record GetEventPhotosQuery(Guid EventId, string UserId) : IRequest<EventPhotoListDto>;

/// <summary>A member or admin adds a photo (re-encoded like event images, plus a square thumbnail).</summary>
public sealed record AddEventPhotoCommand(Guid EventId, string UserId, Stream ImageContent, string ContentType) : IRequest<EventPhotoDto>;

/// <summary>The uploader, an organiser or an admin removes a photo.</summary>
public sealed record DeleteEventPhotoCommand(Guid EventId, Guid PhotoId, string UserId) : IRequest;

/// <summary>The photo itself or its thumbnail (served by id, like event images).</summary>
public sealed record GetEventPhotoImageQuery(Guid PhotoId, bool Thumbnail) : IRequest<BlobImage>;
