using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Products.Commands.ReorderProductCategories;

internal sealed class ReorderProductCategoriesHandler(IProductCategoryRepository categoryRepository, IAuditLog auditLog)
    : IRequestHandler<ReorderProductCategoriesCommand, IReadOnlyList<ProductCategoryDto>>
{
    public async ValueTask<IReadOnlyList<ProductCategoryDto>> Handle(ReorderProductCategoriesCommand request, CancellationToken cancellationToken)
    {
        var before = await categoryRepository.GetAll();
        await categoryRepository.Reorder(request.OrderedIds);
        var after = await categoryRepository.GetAll();

        if (!before.Select(c => c.Id).SequenceEqual(after.Select(c => c.Id)))
        {
            await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductCategoriesReordered, "ProductCategory")
            {
                Before = new { order = before.Select(c => c.Name).ToList() },
                After = new { order = after.Select(c => c.Name).ToList() }
            }, cancellationToken);
        }
        return after.Select(c => c.ToDto()).ToList();
    }
}
