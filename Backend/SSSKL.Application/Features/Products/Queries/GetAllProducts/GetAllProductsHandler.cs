using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Products.Queries.GetAllProducts;

internal sealed class GetAllProductsHandler(IProductRepository productRepository, IGlobalSettingRepository settingRepository)
    : IRequestHandler<GetAllProductsQuery, IReadOnlyList<ProductDto>>
{
    public async ValueTask<IReadOnlyList<ProductDto>> Handle(GetAllProductsQuery request, CancellationToken cancellationToken)
    {
        var threshold = await LowStock.GetThreshold(settingRepository);
        var products = await productRepository.GetAll();
        return products.Select(p => p.ToDto(threshold)).ToList();
    }
}
