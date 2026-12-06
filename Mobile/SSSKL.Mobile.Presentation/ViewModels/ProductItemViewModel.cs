using CommunityToolkit.Mvvm.ComponentModel;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A product tile in the Kassa.</summary>
/// <param name="isFrequent">One of your most ordered products: listed first, with a star.</param>
public sealed partial class ProductItemViewModel(OrderProduct product, bool isFrequent = false) : ObservableObject
{
    public bool IsFrequent => isFrequent;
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
