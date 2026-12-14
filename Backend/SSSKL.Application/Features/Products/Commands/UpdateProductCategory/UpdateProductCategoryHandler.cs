using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Products.Commands.UpdateProductCategory;

internal sealed class UpdateProductCategoryHandler(IProductCategoryRepository categoryRepository, IAuditLog auditLog)
    : IRequestHandler<UpdateProductCategoryCommand, ProductCategoryDto>
{
    public async ValueTask<ProductCategoryDto> Handle(UpdateProductCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await categoryRepository.GetById(request.Id);
        var oldName = category.Name;
        category.Name = ProductCategoryNames.Normalize(request.Name);
        if (category.Name == oldName) return category.ToDto();

        await categoryRepository.Update(category);
        await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductCategoryUpdated, "ProductCategory", category.Id.ToString(), category.Name)
        {
            Before = new { name = oldName },
            After = new { name = category.Name }
        }, cancellationToken);
        return category.ToDto();
    }
}
