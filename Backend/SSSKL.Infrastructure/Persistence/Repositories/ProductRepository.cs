using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class ProductRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IProductRepository
{
    public async Task<int> GetCount()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Product.CountAsync();
    }

    public async Task<Product> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var entry = await context.Product
            .Include(p => p.Category)
            .Include(p => p.Image)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (entry != null)
        {
            return entry;
        }

        throw new NotFoundException("Product not found");
    }

    public async Task<IList<Product>> GetByIds(IEnumerable<Guid> ids)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return new List<Product>();

        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Product
            .Include(p => p.Category)
            .Where(p => idList.Contains(p.Id))
            .ToListAsync();
    }

    public async Task<IList<Product>> GetAll()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var list = await context.Product
            .Include(p => p.Category)
            .OrderByDescending(x => x.Orders.Count)
            .ToListAsync();
        return list;
    }
    
    public async Task<IList<Product>> GetAll(int skip, int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var list = await context.Product
            .Include(p => p.Category)
            .OrderByDescending(x => x.Orders.Count)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
        return list;
    }
    
    public async Task<IList<Product>> GetAllAvailable()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var list = await context.Product
            .Include(p => p.Category)
            .Where(x => !x.TrackStock || x.Stock > 0)
            .OrderByDescending(x => x.Orders.Count)
            .ToListAsync();
        return list;
    }

    public async Task<IList<Product>> Search(string term, int take, bool availableOnly)
    {
        var lower = term.ToLowerInvariant();
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var query = context.Product
            .AsNoTracking()
            .Where(p => p.Name.ToLower().Contains(lower));
        if (availableOnly)
        {
            query = query.Where(p => !p.TrackStock || p.Stock > 0);
        }
        return await query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Take(take)
            .ToListAsync();
    }

    public async Task Create(Product obj)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await EnsureNameIsUnique(context, obj);
        context.Product.Add(obj);
        await context.SaveChangesAsync();
    }

    public async Task Update(Product obj)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await EnsureNameIsUnique(context, obj);
        var existing = await context.Product.FirstOrDefaultAsync(p => p.Id == obj.Id)
                       ?? throw new NotFoundException("Product Not Found");
        // Copies the scalar values and CategoryId; the loaded category and image aren't written back.
        // The image changes only through ReplaceImage, so a concurrent upload isn't undone.
        var entry = context.Entry(existing);
        entry.CurrentValues.SetValues(obj);
        entry.Property(p => p.ImageId).IsModified = false;
        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var entry = await context.Product
            .Include(p => p.Image)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (entry != null)
        {
            context.Product.Remove(entry);
            if (entry.Image != null) context.ProductImage.Remove(entry.Image);
            await context.SaveChangesAsync();
        }
        else throw new NotFoundException("Product Not Found");
    }

    public async Task<ProductImage?> ReplaceImage(Guid productId, ProductImage? image)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var product = await context.Product
            .Include(p => p.Image)
            .FirstOrDefaultAsync(p => p.Id == productId)
            ?? throw new NotFoundException("Product Not Found");

        var old = product.Image;
        if (image != null) context.ProductImage.Add(image);
        product.Image = image;
        product.ImageId = image?.Id;
        if (old != null) context.ProductImage.Remove(old);
        await context.SaveChangesAsync();
        return old;
    }

    // Product.Name has a unique index; report a clash as 409 instead of an unhandled DbUpdateException.
    private static async Task EnsureNameIsUnique(ApplicationDbContext context, Product obj)
    {
        if (await context.Product.AnyAsync(p => p.Name == obj.Name && p.Id != obj.Id))
        {
            throw new ConflictException($"A product named '{obj.Name}' already exists.");
        }
    }
}
