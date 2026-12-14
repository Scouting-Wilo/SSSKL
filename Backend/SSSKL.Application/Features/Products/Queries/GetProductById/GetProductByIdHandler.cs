using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Products.Queries.GetProductById;

internal sealed class GetProductByIdHandler(IProductRepository productRepository, IGlobalSettingRepository settingRepository)
    : IRequestHandler<GetProductByIdQuery, ProductDto>
{
    public async ValueTask<ProductDto> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetById(request.Id);
        return product.ToDto(await LowStock.GetThreshold(settingRepository));
    }
}
