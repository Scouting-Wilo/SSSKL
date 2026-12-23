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

/// <summary>All of the event's photos as one zip, for someone who may see the event.</summary>
public sealed record GetEventPhotosArchiveQuery(Guid EventId, string UserId) : IRequest<EventPhotosArchive>;

/// <summary>A zip to stream: its file name and a writer that adds the photos one at a time (never all in memory).</summary>
public sealed record EventPhotosArchive(string FileName, int Count, Func<Stream, CancellationToken, Task> WriteToAsync);
