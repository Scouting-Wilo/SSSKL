using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Products;

internal static class ProductAudit
{
    public static Dictionary<string, object?> Snapshot(Product product) => new()
    {
        ["name"] = product.Name,
        ["description"] = product.Description,
        ["price"] = product.Price,
        ["stock"] = product.Stock,
        ["trackStock"] = product.TrackStock,
        ["enableLeaderboard"] = product.EnableLeaderboard,
        ["category"] = product.Category?.Name
    };
}
