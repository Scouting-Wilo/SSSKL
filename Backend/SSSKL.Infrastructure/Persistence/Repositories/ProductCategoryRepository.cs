using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class ProductCategoryRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IProductCategoryRepository
{
    public async Task<IList<ProductCategory>> GetAll()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.ProductCategory
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<ProductCategory> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.ProductCategory.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id)
               ?? throw new NotFoundException("Product category not found");
    }

    public async Task Create(ProductCategory category)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await EnsureNameIsUnique(context, category);
        var last = await context.ProductCategory.MaxAsync(c => (int?)c.SortOrder);
        category.SortOrder = (last ?? -1) + 1;
        context.ProductCategory.Add(category);
        await context.SaveChangesAsync();
    }

    public async Task Update(ProductCategory category)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await EnsureNameIsUnique(context, category);
        var existing = await context.ProductCategory.FirstOrDefaultAsync(c => c.Id == category.Id)
                       ?? throw new NotFoundException("Product category not found");
        existing.Name = category.Name;
        await context.SaveChangesAsync();
    }

    public async Task Reorder(IReadOnlyList<Guid> orderedIds)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var categories = await context.ProductCategory
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync();
        var position = orderedIds
            .Distinct()
            .Select((id, index) => (id, index))
            .ToDictionary(x => x.id, x => x.index);

        var ordered = categories
            .OrderBy(c => position.TryGetValue(c.Id, out var index) ? index : int.MaxValue)
            .ToList(); // stable: the rest keep their old order
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SortOrder = i;
        }
        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var strategyContext = await dbContextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await dbContextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync();
            var existing = await context.ProductCategory.FirstOrDefaultAsync(c => c.Id == id)
                           ?? throw new NotFoundException("Product category not found");

            // The foreign key also sets CategoryId to null; doing it here doesn't depend on the database's cascade.
            await context.Product
                .Where(p => p.CategoryId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CategoryId, (Guid?)null));
            context.ProductCategory.Remove(existing);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
        });
    }

    private static async Task EnsureNameIsUnique(ApplicationDbContext context, ProductCategory category)
    {
        if (await context.ProductCategory.AnyAsync(c => c.Name == category.Name && c.Id != category.Id))
        {
            throw new ConflictException($"Er bestaat al een categorie '{category.Name}'.");
        }
    }
}
