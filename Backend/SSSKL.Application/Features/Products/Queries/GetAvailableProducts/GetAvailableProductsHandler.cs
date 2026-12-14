using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Products.Queries.GetAvailableProducts;

internal sealed class GetAvailableProductsHandler(IProductRepository productRepository, IGlobalSettingRepository settingRepository)
    : IRequestHandler<GetAvailableProductsQuery, IReadOnlyList<ProductDto>>
{
    public async ValueTask<IReadOnlyList<ProductDto>> Handle(GetAvailableProductsQuery request, CancellationToken cancellationToken)
    {
        var threshold = await LowStock.GetThreshold(settingRepository);
        var products = await productRepository.GetAllAvailable();
        return products.Select(p => p.ToDto(threshold)).ToList();
    }
}
