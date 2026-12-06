using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Products;

public static class ProductMappings
{
    /// <summary>Maps a product to its DTO.</summary>
    /// <param name="lowStockThreshold">Fills <see cref="ProductDto.IsLowStock"/>; see <see cref="LowStock"/>.</param>
    public static ProductDto ToDto(this Product p, int lowStockThreshold = Product.DefaultLowStockThreshold) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Description = p.Description,
        Price = p.Price,
        Stock = p.Stock,
        EnableLeaderboard = p.EnableLeaderboard,
        TrackStock = p.TrackStock,
        IsLowStock = p.IsLowStock(lowStockThreshold)
    };
}
