namespace SSSKL.Domain.Entities;

/// <summary>
/// A group of products on the POS (e.g. "Bier", "Fris", "Snacks"). Admins manage them on the products page;
/// deleting one moves its products to "no category".
/// </summary>
public class ProductCategory : BaseModel
{
    public const int MaxNameLength = 50;

    public string Name { get; set; } = string.Empty;

    /// <summary>The position on the POS, lowest first.</summary>
    public int SortOrder { get; set; }
}
