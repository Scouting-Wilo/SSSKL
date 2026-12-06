using SSSKL.Domain.Entities;

namespace SSSKL.Application.Shared;

/// <summary>Low-saldo and low-stock pushes. Thresholds are global settings.</summary>
public interface IPushWarnings
{
    /// <summary>Warns users whose saldo just dropped below the threshold.</summary>
    Task CheckBalancesAsync(IEnumerable<BalanceChange> changes);

    /// <summary>Weekly reminder for users whose saldo is below the <c>SaldoReminderThreshold</c> setting (default 0, i.e. negative).</summary>
    Task RemindNegativeBalancesAsync(DateTime now);

    /// <summary>Tells admins when a product's stock just dropped to the threshold.</summary>
    Task CheckStockAsync(IEnumerable<StockChange> changes);
}

public sealed record BalanceChange(string UserId, decimal Before, decimal After);

public sealed record StockChange(Product Product, int Before);
