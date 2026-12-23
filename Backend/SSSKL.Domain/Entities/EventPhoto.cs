namespace SSSKL.Domain.Entities;

/// <summary>
/// A photo a member added to an event (after a weekend or a bar evening): a JPEG re-encoded like event images
/// (<see cref="FileName"/>) plus a square thumbnail for the grid (<see cref="ThumbnailFileName"/>), both in blob
/// storage. Who may see the event may see its photos; the uploader, organisers and admins remove them.
/// </summary>
public class EventPhoto : BaseModel
{
    public Guid EventId { get; set; }
    public Event Event { get; set; } = default!;

    public string UploadedById { get; set; } = string.Empty;
    public ApplicationUser UploadedBy { get; set; } = default!;

    public string FileName { get; set; } = string.Empty;
    public string ThumbnailFileName { get; set; } = string.Empty;

    /// <summary>The thumbnail's width and height in pixels (a centre square).</summary>
    public const int ThumbnailSize = 480;
}
