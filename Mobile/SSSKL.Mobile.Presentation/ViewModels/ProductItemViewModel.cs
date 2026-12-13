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

    public string PriceText => Display.Money(product.Price);

    public string Description => isFrequent
        ? $"{product.Name}, {Display.Money(product.Price)}, {Localization.Texts.FrequentlyOrdered}"
        : $"{product.Name}, {Display.Money(product.Price)}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
