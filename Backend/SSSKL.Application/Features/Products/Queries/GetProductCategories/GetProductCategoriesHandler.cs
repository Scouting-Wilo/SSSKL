using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Products.Queries.GetProductCategories;

internal sealed class GetProductCategoriesHandler(IProductCategoryRepository categoryRepository)
    : IRequestHandler<GetProductCategoriesQuery, IReadOnlyList<ProductCategoryDto>>
{
    public async ValueTask<IReadOnlyList<ProductCategoryDto>> Handle(GetProductCategoriesQuery request, CancellationToken cancellationToken)
    {
        var categories = await categoryRepository.GetAll();
        return categories.Select(c => c.ToDto()).ToList();
    }
}
