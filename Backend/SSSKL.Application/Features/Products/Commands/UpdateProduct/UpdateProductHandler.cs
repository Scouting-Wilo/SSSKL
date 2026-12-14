using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Products.Commands.UpdateProduct;

internal sealed class UpdateProductHandler(
    IProductRepository productRepository,
    IProductCategoryRepository categoryRepository,
    IAuditLog auditLog)
    : IRequestHandler<UpdateProductCommand>
{
    public async ValueTask<Unit> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Product;
        var existing = await productRepository.GetById(request.Id);
        var before = ProductAudit.Snapshot(existing);

        existing.Name = dto.Name;
        existing.Description = dto.Description ?? string.Empty;
        existing.Price = dto.Price;
        existing.Stock = dto.Stock;
        existing.EnableLeaderboard = dto.EnableLeaderboard;
        if (dto.TrackStock is { } trackStock)
            existing.TrackStock = trackStock;
        // Null: unchanged (clients that don't know categories); Guid.Empty: no category.
        if (dto.CategoryId is { } categoryId)
        {
            var category = await ProductCategoryLookup.Find(categoryRepository, categoryId);
            existing.CategoryId = category?.Id;
            existing.Category = category;
        }

        await productRepository.Update(existing);

        if (AuditDiff.Changes(before, ProductAudit.Snapshot(existing)) is (var changedBefore, var changedAfter))
        {
            await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductUpdated, "Product", existing.Id.ToString(), existing.Name)
            {
                Before = changedBefore,
                After = changedAfter
            }, cancellationToken);
        }

        return Unit.Value;
    }
}
