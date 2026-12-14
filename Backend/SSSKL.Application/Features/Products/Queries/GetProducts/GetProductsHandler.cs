using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Products.Queries.GetProducts;

internal sealed class GetProductsHandler(IProductRepository productRepository, IGlobalSettingRepository settingRepository)
    : IRequestHandler<GetProductsQuery, PaginationObject<ProductDto>>
{
    public async ValueTask<PaginationObject<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        var threshold = await LowStock.GetThreshold(settingRepository);
        var products = await productRepository.GetAll(request.Skip, request.Take);
        var totalCount = await productRepository.GetCount();

        return new PaginationObject<ProductDto>
        {
            Items = products.Select(p => p.ToDto(threshold)).ToList(),
            TotalCount = totalCount
        };
    }
}
