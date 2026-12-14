using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Products.Commands.UpdateProductImage;

internal sealed class UpdateProductImageHandler(
    IProductRepository productRepository,
    IGlobalSettingRepository settingRepository,
    IBlobStorageAgent blobStorageAgent,
    IAuditLog auditLog) : IRequestHandler<UpdateProductImageCommand, ProductDto>
{
    /// <summary>The picture's side in pixels: sharp on a POS tile on a retina screen, small enough for a kiosk on Wi-Fi.</summary>
    public const int Size = 512;

    public async ValueTask<ProductDto> Handle(UpdateProductImageCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request.ImageContent);

        // Throws NotFoundException (404) before anything is uploaded.
        var product = await productRepository.GetById(request.Id);

        var contentType = ContentTypeToExtensionMapper.NormalizeContentType(request.ContentType)
            ?? throw new ArgumentException(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(contentType))
            throw new ArgumentException(WebImage.HeicMessage);

        // Re-encoded: metadata stripped, orientation applied, centre square of at most 512 px, JPEG.
        await using var jpeg = await WebImage.ReencodeSquareAsync(request.ImageContent, Size, cancellationToken);
        var blobItem = await blobStorageAgent.UploadFileToBlobAsync(
            $"product-{product.Id}-{Guid.NewGuid()}.{WebImage.Extension}", WebImage.ContentType, jpeg);

        var image = ProductImage.ToProductImage(blobItem);
        var old = await productRepository.ReplaceImage(product.Id, image);
        if (old != null)
        {
            await blobStorageAgent.DeleteFileToBlobAsync(old.FileName);
        }

        product.ImageId = image.Id;
        product.Image = image;
        await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductImageUpdated, "Product", product.Id.ToString(), product.Name),
            cancellationToken);
        return product.ToDto(await LowStock.GetThreshold(settingRepository));
    }
}
