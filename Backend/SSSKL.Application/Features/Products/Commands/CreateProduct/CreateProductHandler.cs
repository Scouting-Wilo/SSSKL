using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Products.Commands.CreateProduct;

internal sealed class CreateProductHandler(
    IProductRepository productRepository,
    IProductCategoryRepository categoryRepository,
    IAuditLog auditLog)
    : IRequestHandler<CreateProductCommand, ProductDto>
{
    public async ValueTask<ProductDto> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Product;
        var category = await ProductCategoryLookup.Find(categoryRepository, dto.CategoryId);
        var product = new Product
        {
            Name = dto.Name,
            Description = dto.Description ?? string.Empty,
            Price = dto.Price,
            Stock = dto.Stock,
            EnableLeaderboard = dto.EnableLeaderboard,
            TrackStock = dto.TrackStock ?? true,
            CategoryId = category?.Id
        };

        await productRepository.Create(product);
        product.Category = category; // after saving, so the category isn't inserted again
        await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductCreated, "Product", product.Id.ToString(), product.Name)
        {
            After = ProductAudit.Snapshot(product)
        }, cancellationToken);
        return product.ToDto();
    }
}
