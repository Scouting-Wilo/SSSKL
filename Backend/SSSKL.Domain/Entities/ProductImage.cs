namespace SSSKL.Domain.Entities;

/// <summary>A product's picture on the POS: a square JPEG, stored in blob storage.</summary>
public class ProductImage : BlobStorageItem
{
    public static ProductImage ToProductImage(BlobStorageItem item) => new()
    {
        Id = Guid.NewGuid(),
        FileName = item.FileName,
        Uri = item.Uri,
        ContentType = item.ContentType,
        CreatedOn = item.CreatedOn == default ? DateTime.UtcNow : item.CreatedOn
    };
}
