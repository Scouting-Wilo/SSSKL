using Mediator;
using SSSKL.Application.Features.Blobs.Queries.GetBlobImage;
using SSSKL.Application.Features.Maintenance;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Events.Photos;

/// <summary>Shared rules: the event must be visible; members and admins add; the uploader, organisers and admins remove.</summary>
internal static class EventPhotoAccess
{
    public static async Task<(Event Event, IList<string> Roles, bool IsAdmin)> Get(
        IEventRepository events, IUserRoleProvider roleProvider, Guid eventId, string userId)
    {
        var e = await events.GetVisible(roleProvider, eventId, userId);
        var roles = await roleProvider.GetRoles(userId);
        return (e, roles, roles.Contains(Roles.Admin));
    }

    public static bool CanUpload(IList<string> roles) => roles.Contains(Roles.Admin) || roles.Contains(Roles.User);

    public static bool CanDelete(EventPhoto photo, Event e, string userId, bool isAdmin) =>
        isAdmin || photo.UploadedById == userId || e.IsOrganiser(userId);

    public static async Task<int> MaxPhotos(IGlobalSettingRepository settings)
    {
        var max = await RetentionSettings.Days(settings, GlobalSettingsKeys.EventPhotosMaxPerEvent,
            GlobalSettingsKeys.DefaultEventPhotosMaxPerEvent);
        return max > 0 ? max : GlobalSettingsKeys.DefaultEventPhotosMaxPerEvent;
    }

    public static EventPhotoDto ToDto(this EventPhoto photo, string uploaderName, bool canDelete) => new()
    {
        Id = photo.Id,
        ImageUrl = $"/api/v1/blob/event/photo/{photo.Id}",
        ThumbnailUrl = $"/api/v1/blob/event/photo/{photo.Id}/thumbnail",
        UploadedById = photo.UploadedById,
        UploadedByName = uploaderName,
        CreatedOn = photo.CreatedOn,
        CanDelete = canDelete
    };

    public static string NameOf(ApplicationUser? user) => user?.FullName ?? "";

    /// <summary>Deletes the photo's two blobs (best effort: a missing blob is fine).</summary>
    public static async Task DeleteBlobs(IBlobStorageAgent blobs, EventPhoto photo)
    {
        await blobs.DeleteFileToBlobAsync(photo.FileName);
        await blobs.DeleteFileToBlobAsync(photo.ThumbnailFileName);
    }
}

internal sealed class GetEventPhotosHandler(
    IEventRepository events, IEventPhotoRepository photos, IUserRoleProvider roleProvider, IGlobalSettingRepository settings)
    : IRequestHandler<GetEventPhotosQuery, EventPhotoListDto>
{
    public async ValueTask<EventPhotoListDto> Handle(GetEventPhotosQuery request, CancellationToken cancellationToken)
    {
        var (e, roles, isAdmin) = await EventPhotoAccess.Get(events, roleProvider, request.EventId, request.UserId);
        var list = await photos.GetForEvent(request.EventId);
        var max = await EventPhotoAccess.MaxPhotos(settings);
        return new EventPhotoListDto
        {
            Items = list.Select(p => p.ToDto(EventPhotoAccess.NameOf(p.UploadedBy),
                EventPhotoAccess.CanDelete(p, e, request.UserId, isAdmin))).ToList(),
            CanUpload = EventPhotoAccess.CanUpload(roles) && list.Count < max,
            MaxPhotos = max
        };
    }
}

internal sealed class AddEventPhotoHandler(
    IEventRepository events,
    IEventPhotoRepository photos,
    IUserRoleProvider roleProvider,
    IGlobalSettingRepository settings,
    IApplicationUserRepository users,
    IBlobStorageAgent blobs) : IRequestHandler<AddEventPhotoCommand, EventPhotoDto>
{
    public async ValueTask<EventPhotoDto> Handle(AddEventPhotoCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request.ImageContent);
        var (_, roles, _) = await EventPhotoAccess.Get(events, roleProvider, request.EventId, request.UserId);
        if (!EventPhotoAccess.CanUpload(roles))
            throw new UnauthorizedAccessException("Only members and admins can add photos.");
        var max = await EventPhotoAccess.MaxPhotos(settings);
        if (await photos.CountForEvent(request.EventId) >= max)
            throw new ConflictException($"Dit evenement heeft al {max} foto's.");

        var normalized = ContentTypeToExtensionMapper.NormalizeContentType(request.ContentType)
                         ?? throw new ArgumentException(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(normalized))
            throw new ArgumentException(WebImage.HeicMessage);

        // Metadata stripped, orientation applied, at most 2048 px; the thumbnail is cut from that JPEG.
        await using var jpeg = await WebImage.ReencodeAsync(request.ImageContent, cancellationToken);
        jpeg.Position = 0;
        await using var thumbnail = await WebImage.ReencodeSquareAsync(jpeg, EventPhoto.ThumbnailSize, cancellationToken);
        jpeg.Position = 0;

        var id = Guid.NewGuid();
        var image = await blobs.UploadFileToBlobAsync($"event-photo-{id}.{WebImage.Extension}", WebImage.ContentType, jpeg);
        BlobStorageItem? thumb = null;
        var photo = new EventPhoto
        {
            Id = id,
            EventId = request.EventId,
            UploadedById = request.UserId,
            FileName = image.FileName,
            CreatedOn = DateTime.UtcNow
        };
        try
        {
            thumb = await blobs.UploadFileToBlobAsync($"event-photo-{id}-thumb.{WebImage.Extension}", WebImage.ContentType, thumbnail);
            photo.ThumbnailFileName = thumb.FileName;
            await photos.Add(photo);
        }
        catch
        {
            // Don't leave orphaned blobs behind.
            await blobs.DeleteFileToBlobAsync(image.FileName);
            if (thumb != null)
                await blobs.DeleteFileToBlobAsync(thumb.FileName);
            throw;
        }

        var uploader = await users.GetById(request.UserId);
        return photo.ToDto(EventPhotoAccess.NameOf(uploader), canDelete: true);
    }
}

internal sealed class DeleteEventPhotoHandler(
    IEventRepository events, IEventPhotoRepository photos, IUserRoleProvider roleProvider, IBlobStorageAgent blobs)
    : IRequestHandler<DeleteEventPhotoCommand>
{
    public async ValueTask<Unit> Handle(DeleteEventPhotoCommand request, CancellationToken cancellationToken)
    {
        var (e, _, isAdmin) = await EventPhotoAccess.Get(events, roleProvider, request.EventId, request.UserId);
        var photo = await photos.GetById(request.PhotoId);
        if (photo == null || photo.EventId != request.EventId)
            throw new NotFoundException("Photo not found");
        if (!EventPhotoAccess.CanDelete(photo, e, request.UserId, isAdmin))
            throw new UnauthorizedAccessException("Only the uploader, an organiser or an admin can remove this photo.");

        await photos.Delete(photo.Id);
        await EventPhotoAccess.DeleteBlobs(blobs, photo);
        return Unit.Value;
    }
}

internal sealed class GetEventPhotoImageHandler(IEventPhotoRepository photos, IBlobStorageAgent blobs)
    : IRequestHandler<GetEventPhotoImageQuery, BlobImage>
{
    public async ValueTask<BlobImage> Handle(GetEventPhotoImageQuery request, CancellationToken cancellationToken)
    {
        var photo = await photos.GetById(request.PhotoId) ?? throw new NotFoundException("Photo not found");
        var stream = await blobs.OpenDownloadStreamAsync(request.Thumbnail ? photo.ThumbnailFileName : photo.FileName);
        return new BlobImage(stream, WebImage.ContentType);
    }
}
