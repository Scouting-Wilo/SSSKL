using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Products.Commands.DeleteProductCategory;

internal sealed class DeleteProductCategoryHandler(IProductCategoryRepository categoryRepository, IAuditLog auditLog)
    : IRequestHandler<DeleteProductCategoryCommand>
{
    public async ValueTask<Unit> Handle(DeleteProductCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await categoryRepository.GetById(request.Id);
        await categoryRepository.Delete(category.Id);
        await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductCategoryDeleted, "ProductCategory", category.Id.ToString(), category.Name)
        {
            Before = new { name = category.Name }
        }, cancellationToken);

        return Unit.Value;
    }
}
