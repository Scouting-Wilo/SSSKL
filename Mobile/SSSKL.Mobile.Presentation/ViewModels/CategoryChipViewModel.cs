using CommunityToolkit.Mvvm.ComponentModel;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A category chip above the Kassa's products: "Alles", a category, or "Overig" (no category).</summary>
public sealed partial class CategoryChipViewModel(string key, string name) : ObservableObject
{
    /// <summary>The key of the chip that shows every product.</summary>
    public const string AllKey = "all";

    /// <summary>The key of the chip for products without a (known) category.</summary>
    public const string UncategorizedKey = "none";

    public string Key => key;
    public string Name => name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    public partial bool IsActive { get; set; }

    /// <summary>How many selected products are in this category, so a selection elsewhere stays visible.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(Description))]
    public partial int SelectedCount { get; set; }

    public bool HasSelection => SelectedCount > 0;

    /// <summary>For screen readers, e.g. "Bier, 2 gekozen, geselecteerd".</summary>
    public string Description => name
        + (SelectedCount > 0 ? ", " + Localization.Texts.CategorySelectedCount(SelectedCount) : "")
        + (IsActive ? ", " + Localization.Texts.CategoryActive : "");
}
