using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IProductCategoryRepository
{
    /// <summary>All categories in POS order (<see cref="ProductCategory.SortOrder"/>, then name).</summary>
    Task<IList<ProductCategory>> GetAll();
    /// <summary>Throws NotFoundException for an unknown id.</summary>
    Task<ProductCategory> GetById(Guid id);
    /// <summary>Adds the category at the end of the list; throws ConflictException when the name is taken.</summary>
    Task Create(ProductCategory category);
    /// <summary>Saves the name; throws ConflictException when the name is taken, NotFoundException for an unknown id.</summary>
    Task Update(ProductCategory category);
    /// <summary>Sets the order to that of <paramref name="orderedIds"/>; categories not in it follow, in their old order.</summary>
    Task Reorder(IReadOnlyList<Guid> orderedIds);
    /// <summary>Deletes the category; its products move to "no category". Throws NotFoundException for an unknown id.</summary>
    Task Delete(Guid id);
}
