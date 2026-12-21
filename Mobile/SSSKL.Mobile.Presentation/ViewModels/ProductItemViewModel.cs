using CommunityToolkit.Mvvm.ComponentModel;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A product tile in the Kassa.</summary>
/// <param name="isFrequent">One of your most ordered products: listed first, with a star.</param>
/// <param name="imageUrl">The picture's absolute URL; null: none (the tile shows only the name and price).</param>
/// <param name="categoryKey">The category chip it belongs to (<see cref="CategoryChipViewModel.Key"/>).</param>
public sealed partial class ProductItemViewModel(
    OrderProduct product, bool isFrequent = false, string? imageUrl = null, string categoryKey = CategoryChipViewModel.UncategorizedKey) : ObservableObject
{
    public bool IsFrequent => isFrequent;
    public string? ImageUrl => imageUrl;
    public bool HasImage => imageUrl is not null;
    public string CategoryKey => categoryKey;
    public Guid Id => product.Id;
    public string Name => product.Name;
    public decimal Price => product.Price;
    public int Stock => product.Stock;
    public bool IsOutOfStock => product.TrackStock && product.Stock <= 0;

    /// <summary>"Nog 3" when the stock is tracked and low, "Op" when it ran out (cached or offline data); null otherwise.</summary>
    public string? StockText => !product.TrackStock ? null
        : product.Stock <= 0 ? Localization.Texts.OutOfStock
        : product.IsLowStock ? Localization.Texts.StockLeft(product.Stock)
        : null;

    public bool HasStockText => StockText is not null;

    public string PriceText => Display.Money(product.Price);

    public string Description => string.Join(", ", new[]
    {
        product.Name, Display.Money(product.Price), StockText?.ToLowerInvariant(), isFrequent ? Localization.Texts.FrequentlyOrdered : null,
    }.Where(part => part is not null));

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
