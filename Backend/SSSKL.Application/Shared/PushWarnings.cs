using System.Globalization;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Application.Features.Products;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Shared;

internal sealed class PushWarnings(
    IGlobalSettingRepository settings,
    IApplicationUserRepository userRepository,
    IRoleRepository roleRepository,
    IUserNotifier userNotifier) : IPushWarnings
{
    internal static readonly TimeSpan NegativeReminderInterval = TimeSpan.FromDays(7);
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");
    /// <summary>Mijn saldo with "Zo waardeer je op" opened.</summary>
    internal const string SaldoLink = "/orders/saldo?opwaarderen=1";

    public async Task CheckBalancesAsync(IEnumerable<BalanceChange> changes)
    {
        var threshold = await GetDecimalSetting(GlobalSettingsKeys.LowBalanceThreshold, GlobalSettingsKeys.DefaultLowBalanceThreshold);
        var crossed = changes.Where(c => c.Before >= threshold && c.After < threshold).ToList();
        if (crossed.Count == 0) return;

        foreach (var change in crossed)
        {
            await userNotifier.NotifyAsync(
                change.UserId,
                change.After < 0 ? "Je saldo is negatief" : "Je saldo is laag",
                $"Je saldo is {FormatMoney(change.After)}. Tik hier om te zien hoe je opwaardeert.",
                SaldoLink,
                sendPush: true,
                type: NotificationType.LowBalance);
        }

        await userRepository.SetLowBalanceNotifiedOn(crossed.Select(c => c.UserId), DateTime.UtcNow);
    }

    public async Task RemindNegativeBalancesAsync(DateTime now)
    {
        var threshold = await GetDecimalSetting(GlobalSettingsKeys.SaldoReminderThreshold, GlobalSettingsKeys.DefaultSaldoReminderThreshold);
        var userIds = await userRepository.GetIdsWithSaldoBelowNotNotifiedSince(threshold, now - NegativeReminderInterval);
        if (userIds.Count == 0) return;

        // Mark first: a crash halfway must not send everyone the reminder again on the next run.
        await userRepository.SetLowBalanceNotifiedOn(userIds, now);
        var users = await userRepository.GetByIds(userIds);
        foreach (var user in users)
        {
            await userNotifier.NotifyAsync(
                user.Id,
                user.Saldo < 0 ? "Je saldo is negatief" : "Je saldo is laag",
                $"Je saldo staat op {FormatMoney(user.Saldo)}. Tik hier om te zien hoe je opwaardeert.",
                SaldoLink,
                sendPush: true,
                type: NotificationType.LowBalance);
        }
    }

    public async Task CheckStockAsync(IEnumerable<StockChange> changes)
    {
        // Untracked products (Product.TrackStock off) never run low.
        var tracked = changes.Where(c => c.Product.TrackStock).ToList();
        if (tracked.Count == 0) return;

        var threshold = await LowStock.GetThreshold(settings);
        var low = tracked
            .Where(c => c.Before > threshold && c.Product.IsLowStock(threshold))
            .Select(c => c.Product)
            .ToList();
        if (low.Count == 0) return;

        var adminIds = await roleRepository.GetUserIdsInRoles([Roles.Admin]);
        foreach (var product in low)
        {
            await userNotifier.NotifyManyAsync(
                adminIds,
                "Voorraad bijna op",
                product.Stock <= 0
                    ? $"{product.Name} is op."
                    : $"Nog {product.Stock} × {product.Name} op voorraad.",
                "/admin/products",
                sendPush: true,
                type: NotificationType.LowStock);
        }
    }

    private async Task<decimal> GetDecimalSetting(string key, decimal fallback)
    {
        var value = (await settings.GetByKey(key))?.Value;
        return TryParseDecimal(value, out var parsed) ? parsed : fallback;
    }

    /// <summary>Accepts "5", "5.50" and "5,50".</summary>
    internal static bool TryParseDecimal(string? value, out decimal result) =>
        decimal.TryParse(value?.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out result);

    internal static string FormatMoney(decimal amount) => amount.ToString("C", Dutch);
}
