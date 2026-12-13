using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IProductRepository
{
    Task<int> GetCount();
    Task<IList<Product>> GetAll();
    Task<IList<Product>> GetAll(int skip, int take);
    Task<IList<Product>> GetAllAvailable();
    Task<Product> GetById(Guid id);
    Task<IList<Product>> GetByIds(IEnumerable<Guid> ids);
    Task Create(Product obj);
    Task Update(Product obj);
    /// <summary>Deletes the product and its image record (not the blob file).</summary>
    Task Delete(Guid id);
    /// <summary>
    /// Products whose name contains <paramref name="term"/> (case-insensitive), by name;
    /// with <paramref name="availableOnly"/> only those the POS offers (untracked or in stock).
    /// </summary>
    Task<IList<Product>> Search(string term, int take, bool availableOnly);
    /// <summary>
    /// Replaces the product's image record with <paramref name="image"/> (null: removes it) and returns the old one,
    /// whose blob file the caller deletes. Throws NotFoundException for an unknown product.
    /// </summary>
    Task<ProductImage?> ReplaceImage(Guid productId, ProductImage? image);
}