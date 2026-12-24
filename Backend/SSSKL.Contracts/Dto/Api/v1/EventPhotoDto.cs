namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A photo with an event.</summary>
public class EventPhotoDto
{
    public Guid Id { get; set; }

    /// <summary>The photo, at most 2048 px on the long side: <c>/api/v1/blob/event/photo/{id}</c>.</summary>
    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>A square thumbnail for the grid: <c>/api/v1/blob/event/photo/{id}/thumbnail</c>.</summary>
    public string ThumbnailUrl { get; set; } = string.Empty;

    public string UploadedById { get; set; } = string.Empty;
    public string UploadedByName { get; set; } = string.Empty;
    public DateTime CreatedOn { get; set; }

    /// <summary>The uploader, an organiser or an admin.</summary>
    public bool CanDelete { get; set; }
}

/// <summary>An event's photos (<c>GET v1/events/{id}/photos</c>).</summary>
public class EventPhotoListDto
{
    public IList<EventPhotoDto> Items { get; set; } = new List<EventPhotoDto>();

    /// <summary>Members and admins can add photos while the event has fewer than <see cref="MaxPhotos"/>.</summary>
    public bool CanUpload { get; set; }

    public int MaxPhotos { get; set; }
}
