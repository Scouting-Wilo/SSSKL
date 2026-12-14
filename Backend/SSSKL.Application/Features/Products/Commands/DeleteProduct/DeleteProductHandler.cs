using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Products.Commands.DeleteProduct;

internal sealed class DeleteProductHandler(
    IProductRepository productRepository,
    IBlobStorageAgent blobStorageAgent,
    IAuditLog auditLog)
    : IRequestHandler<DeleteProductCommand>
{
    public async ValueTask<Unit> Handle(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        // Throws NotFoundException for an unknown id, which the API turns into a 404.
        var product = await productRepository.GetById(request.Id);
        await productRepository.Delete(request.Id);
        if (product.Image != null)
        {
            await blobStorageAgent.DeleteFileToBlobAsync(product.Image.FileName);
        }
        await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductDeleted, "Product", product.Id.ToString(), product.Name)
        {
            Before = ProductAudit.Snapshot(product)
        }, cancellationToken);

        return Unit.Value;
    }
}
