using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Products;

internal static class ProductCategoryLookup
{
    public const string UnknownCategoryMessage = "Deze categorie bestaat niet (meer).";

    /// <summary>
    /// The category with this id; null for null or <see cref="Guid.Empty"/> (no category).
    /// Throws ArgumentException (400) for an unknown id.
    /// </summary>
    public static async Task<ProductCategory?> Find(IProductCategoryRepository repository, Guid? id)
    {
        if (id is not { } value || value == Guid.Empty) return null;
        try
        {
            return await repository.GetById(value);
        }
        catch (NotFoundException ex)
        {
            throw new ArgumentException(UnknownCategoryMessage, ex);
        }
    }
}
