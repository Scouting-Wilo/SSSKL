namespace SSSKL.Mobile.Presentation.ViewModels;

public sealed record OrderSummary(decimal PerUser, decimal Total);

/// <summary>
/// Cost preview, mirroring CreateOrderHandler (and the SPA's POS): with split each person pays every
/// product's price divided by the number of people, rounded up to the cent, times the amount.
/// </summary>
public static class OrderPricing
{
    public static OrderSummary? Calculate(IEnumerable<decimal> productPrices, int userCount, int amount, bool split) =>
        Calculate(productPrices.Select(price => (price, amount)), userCount, split);

    /// <summary>The same, with an amount per product (2 beers and a cola).</summary>
    public static OrderSummary? Calculate(IEnumerable<(decimal Price, int Amount)> lines, int userCount, bool split)
    {
        var items = lines.ToList();
        if (items.Count == 0 || userCount == 0)
        {
            return null;
        }
        var doSplit = split && userCount > 1;
        var perUserCents = items.Sum(line =>
        {
            var cents = Math.Round(line.Price * 100m, MidpointRounding.AwayFromZero);
            return (doSplit ? Math.Ceiling(cents / userCount) : cents) * line.Amount;
        });
        return new OrderSummary(perUserCents / 100m, perUserCents * userCount / 100m);
    }
}
