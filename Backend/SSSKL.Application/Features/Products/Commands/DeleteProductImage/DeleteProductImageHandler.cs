using MediatR;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Products.Commands.DeleteProductImage;

internal sealed class DeleteProductImageHandler(
    IProductRepository productRepository,
    IBlobStorageAgent blobStorageAgent,
    IAuditLog auditLog) : IRequestHandler<DeleteProductImageCommand>
{
    public async Task Handle(DeleteProductImageCommand request, CancellationToken cancellationToken)
    {
        // Throws NotFoundException (404) for an unknown product.
        var product = await productRepository.GetById(request.Id);
        if (product.ImageId == null) return;

        var old = await productRepository.ReplaceImage(product.Id, null);
        if (old == null) return;

        await blobStorageAgent.DeleteFileToBlobAsync(old.FileName);
        await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductImageDeleted, "Product", product.Id.ToString(), product.Name),
            cancellationToken);
    }
}
