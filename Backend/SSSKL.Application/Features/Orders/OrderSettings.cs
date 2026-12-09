using System.Globalization;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Orders;

/// <summary>Reads the order rules from the global settings.</summary>
public static class OrderSettings
{
    /// <summary>The <see cref="GlobalSettingsKeys.MinimumSaldo"/> setting, or null (no limit) when it is empty or not a number.</summary>
    public static async Task<decimal?> GetMinimumSaldo(IGlobalSettingRepository settings)
    {
        var value = (await settings.GetByKey(GlobalSettingsKeys.MinimumSaldo))?.Value;
        return TryParseDecimal(value, out var minimum) ? minimum : null;
    }

    /// <summary>
    /// How long members can delete their own orders: the <see cref="GlobalSettingsKeys.OrderSelfDeleteHours"/> setting,
    /// <see cref="GlobalSettingsKeys.DefaultOrderSelfDeleteHours"/> when unset or invalid.
    /// </summary>
    public static async Task<TimeSpan> GetSelfDeleteWindow(IGlobalSettingRepository settings)
    {
        var value = (await settings.GetByKey(GlobalSettingsKeys.OrderSelfDeleteHours))?.Value;
        var hours = TryParseDecimal(value, out var parsed) && parsed >= 0
            ? parsed
            : GlobalSettingsKeys.DefaultOrderSelfDeleteHours;
        return TimeSpan.FromHours((double)hours);
    }

    /// <summary>Accepts "5", "-10", "5.50" and "5,50".</summary>
    internal static bool TryParseDecimal(string? value, out decimal result) =>
        decimal.TryParse(value?.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out result);
}
