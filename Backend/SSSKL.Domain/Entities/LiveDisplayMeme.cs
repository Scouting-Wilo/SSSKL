namespace SSSKL.Domain.Entities;

/// <summary>
/// A picture the live display shows between the product leaderboards: a JPEG in blob storage. Admins add and remove
/// them on the "Live display memes" page.
/// </summary>
public class LiveDisplayMeme : BlobStorageItem
{
    public static LiveDisplayMeme ToLiveDisplayMeme(BlobStorageItem item) => new()
    {
        Id = Guid.NewGuid(),
        FileName = item.FileName,
        Uri = item.Uri,
        ContentType = item.ContentType,
        CreatedOn = item.CreatedOn == default ? DateTime.UtcNow : item.CreatedOn
    };
}
