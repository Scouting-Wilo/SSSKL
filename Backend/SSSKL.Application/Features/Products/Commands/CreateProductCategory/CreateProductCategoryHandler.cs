using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Products.Commands.CreateProductCategory;

internal sealed class CreateProductCategoryHandler(IProductCategoryRepository categoryRepository, IAuditLog auditLog)
    : IRequestHandler<CreateProductCategoryCommand, ProductCategoryDto>
{
    public async ValueTask<ProductCategoryDto> Handle(CreateProductCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = new ProductCategory { Name = ProductCategoryNames.Normalize(request.Name) };
        await categoryRepository.Create(category);
        await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductCategoryCreated, "ProductCategory", category.Id.ToString(), category.Name)
        {
            After = new { name = category.Name }
        }, cancellationToken);
        return category.ToDto();
    }
}
