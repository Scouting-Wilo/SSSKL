using System.Globalization;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Products;

/// <summary>Reads the low-stock threshold from the <see cref="GlobalSettingsKeys.LowStockThreshold"/> setting.</summary>
public static class LowStock
{
    /// <summary>The setting's value, or <see cref="Product.DefaultLowStockThreshold"/> when it is unset or not a whole number.</summary>
    public static async Task<int> GetThreshold(IGlobalSettingRepository settings)
    {
        var setting = await settings.GetByKey(GlobalSettingsKeys.LowStockThreshold);
        return int.TryParse(setting?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var threshold) && threshold >= 0
            ? threshold
            : Product.DefaultLowStockThreshold;
    }
}
