using Mediator;
using SSSKL.Application.Features.Products;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Orders.Queries.GetOrderInitialize;

internal sealed class GetOrderInitializeHandler(
    IProductRepository productRepository,
    IApplicationUserRepository applicationUserRepository,
    IProductUserStatRepository productUserStatRepository,
    IProductCategoryRepository productCategoryRepository,
    IGlobalSettingRepository settingRepository)
    : IRequestHandler<GetOrderInitializeQuery, OrderInitializeDto>
{
    public async ValueTask<OrderInitializeDto> Handle(GetOrderInitializeQuery request, CancellationToken cancellationToken)
    {
        var products = await productRepository.GetAllAvailable();
        var users = await applicationUserRepository.GetAll();
        var lowStockThreshold = await LowStock.GetThreshold(settingRepository);

        return new OrderInitializeDto
        {
            Products = products.Select(p => new OrderInitializeProductDto
            {
                Id = p.Id,
                Name = p.Name,
                Stock = p.Stock,
                Price = p.Price,
                TrackStock = p.TrackStock,
                IsLowStock = p.IsLowStock(lowStockThreshold),
                CategoryId = p.CategoryId,
                CategoryName = p.Category?.Name,
                ImageUrl = ProductMappings.ImageUrl(p)
            }).ToList(),
            Users = users.Select(u => new OrderInitializeUserDto
            {
                Id = u.Id,
                FullName = u.FullName,
                ProfilePictureUrl = u.ProfileImageId != null ? $"/api/v1/blob/profilepicture/image/{u.ProfileImageId}" : null
            }).ToList(),
            FrequentProductIds = await GetFrequentProductIds(request.UserId, products),
            Categories = (await productCategoryRepository.GetAll()).Select(c => c.ToDto()).ToList()
        };
    }

    /// <summary>The most products shown first; more would push the rest of the list down too far on a phone.</summary>
    public const int MaxFrequentProducts = 4;

    /// <summary>A product counts as frequent after this many orders.</summary>
    public const int MinOrdersForFrequent = 2;

    private async Task<IList<Guid>> GetFrequentProductIds(string? userId, IList<Product> available)
    {
        if (string.IsNullOrEmpty(userId)) return [];

        var availableIds = available.Select(p => p.Id).ToHashSet();
        var stats = await productUserStatRepository.GetByUserId(userId);
        return stats
            .Where(s => availableIds.Contains(s.ProductId) && s.TotalOrders >= MinOrdersForFrequent)
            .OrderByDescending(s => s.TotalOrders)
            .ThenByDescending(s => s.LastOrderDate)
            .Take(MaxFrequentProducts)
            .Select(s => s.ProductId)
            .ToList();
    }
}
