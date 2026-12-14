using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

/// <summary>Product categories, product pictures and bulk charges (negative top-ups).</summary>
[TestClass]
public class ProductCatalogRepositoryTests : RepositoryTest
{
    private MockDbContextFactory _factory = null!;
    private ProductCategoryRepository _categories = null!;
    private ProductRepository _products = null!;
    private TopUpRepository _topUps = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        InitializeDatabase();
        _factory = new MockDbContextFactory(GetOptions());
        _categories = new ProductCategoryRepository(_factory);
        _products = new ProductRepository(_factory);
        _topUps = new TopUpRepository(_factory);
    }

    [TestCleanup]
    public void TestCleanup() => CleanupDatabase();

    private ApplicationDbContext Context() => new(GetOptions());

    [TestMethod]
    public async Task Create_AppendsAtTheEnd_AndRefusesDuplicateNames()
    {
        var beer = new ProductCategory { Name = "Bier" };
        var soft = new ProductCategory { Name = "Fris" };
        await _categories.Create(beer);
        await _categories.Create(soft);

        (await _categories.GetAll()).Select(c => c.Name).Should().Equal("Bier", "Fris");
        soft.SortOrder.Should().Be(1);

        var duplicate = () => _categories.Create(new ProductCategory { Name = "Bier" });
        await duplicate.Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    public async Task Reorder_PutsListedFirst_AndKeepsTheRestInOrder()
    {
        var a = new ProductCategory { Name = "A" };
        var b = new ProductCategory { Name = "B" };
        var c = new ProductCategory { Name = "C" };
        foreach (var category in new[] { a, b, c }) await _categories.Create(category);

        await _categories.Reorder([c.Id]);

        (await _categories.GetAll()).Select(x => x.Name).Should().Equal("C", "A", "B");
    }

    [TestMethod]
    public async Task Delete_MovesProductsToNoCategory()
    {
        var beer = new ProductCategory { Name = "Bier" };
        await _categories.Create(beer);
        var product = await _products.GetById(TestProduct.Id);
        product.CategoryId = beer.Id;
        await _products.Update(product);
        (await _products.GetById(TestProduct.Id)).Category!.Name.Should().Be("Bier");

        await _categories.Delete(beer.Id);

        var after = await _products.GetById(TestProduct.Id);
        after.CategoryId.Should().BeNull();
        (await _categories.GetAll()).Should().BeEmpty();
    }

    [TestMethod]
    public async Task ReplaceImage_ReturnsTheOldOne_AndUpdateDoesNotUndoIt()
    {
        var first = new ProductImage { FileName = "one.jpg", ContentType = "image/jpeg" };
        var second = new ProductImage { FileName = "two.jpg", ContentType = "image/jpeg" };

        (await _products.ReplaceImage(TestProduct.Id, first)).Should().BeNull();
        var stale = await _products.GetById(TestProduct.Id); // loaded before the next upload
        (await _products.ReplaceImage(TestProduct.Id, second))!.FileName.Should().Be("one.jpg");

        stale.Price = 3m;
        await _products.Update(stale);

        var product = await _products.GetById(TestProduct.Id);
        product.ImageId.Should().Be(second.Id);
        product.Price.Should().Be(3m);
        await using var db = Context();
        (await db.ProductImage.Select(i => i.FileName).ToListAsync()).Should().Equal("two.jpg");
    }

    [TestMethod]
    public async Task Delete_RemovesTheImageRecord()
    {
        await _products.ReplaceImage(TestProduct.Id, new ProductImage { FileName = "one.jpg", ContentType = "image/jpeg" });

        await _products.Delete(TestProduct.Id);

        await using var db = Context();
        (await db.ProductImage.AnyAsync()).Should().BeFalse();
    }

    [TestMethod]
    public async Task CreateRange_BooksEveryChargeAndChangesEachSaldo()
    {
        var other = new ApplicationUser { Id = "other", UserName = "other", Email = "o@t.c", Saldo = 10m };
        await using (var db = Context())
        {
            db.Users.Add(other);
            await db.SaveChangesAsync();
        }

        await _topUps.CreateRange([
            new TopUp { User = TestUser, Saldo = -5m, Description = "Kamp" },
            new TopUp { User = other, Saldo = -5m, Description = "Kamp" }
        ]);

        await using var check = Context();
        (await check.Users.SingleAsync(u => u.Id == TestUser.Id)).Saldo.Should().Be(-5m);
        (await check.Users.SingleAsync(u => u.Id == "other")).Saldo.Should().Be(5m);
        (await check.TopUp.Where(t => t.Description == "Kamp").CountAsync()).Should().Be(2);
    }

    [TestMethod]
    public async Task RecalculateStats_IgnoresCharges()
    {
        await _topUps.Create(new TopUp { User = TestUser, Saldo = 20m });
        await _topUps.CreateRange([new TopUp { User = TestUser, Saldo = -50m, Description = "Contributie" }]);
        var stats = new UserStatRepository(Context(), NSubstitute.Substitute.For<SSSKL.Contracts.Repositories.IProductUserStatRepository>());

        var result = await stats.RecalculateByUserId(TestUser.Id);

        result.TotalTopUp.Should().Be(20m);
        result.MaxSingleTopUp.Should().Be(20m);
    }
}
