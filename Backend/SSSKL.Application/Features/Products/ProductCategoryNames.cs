using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Products;

internal static class ProductCategoryNames
{
    public const string RequiredMessage = "Naam is verplicht.";
    public static readonly string TooLongMessage = $"Naam mag maximaal {ProductCategory.MaxNameLength} tekens bevatten.";

    /// <summary>The trimmed name; ArgumentException (400) when it is empty or too long.</summary>
    public static string Normalize(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0) throw new ArgumentException(RequiredMessage);
        if (trimmed.Length > ProductCategory.MaxNameLength) throw new ArgumentException(TooLongMessage);
        return trimmed;
    }
}
