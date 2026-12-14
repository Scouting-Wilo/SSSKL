using AwesomeAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SSSKL.Application.Features.Products.Commands.CreateProduct;
using SSSKL.Application.Features.Products.Commands.CreateProductCategory;
using SSSKL.Application.Features.Products.Commands.DeleteProduct;
using SSSKL.Application.Features.Products.Commands.DeleteProductCategory;
using SSSKL.Application.Features.Products.Commands.DeleteProductImage;
using SSSKL.Application.Features.Products.Commands.ReorderProductCategories;
using SSSKL.Application.Features.Products.Commands.UpdateProduct;
using SSSKL.Application.Features.Products.Commands.UpdateProductCategory;
using SSSKL.Application.Features.Products.Commands.UpdateProductImage;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Products;

/// <summary>Product categories and pictures.</summary>
[TestClass]
public class ProductCatalogHandlerTests
{
    private IProductRepository _products = null!;
    private IProductCategoryRepository _categories = null!;
    private IBlobStorageAgent _blobs = null!;
    private IAuditLog _audit = null!;
    private readonly ProductCategory _beer = new() { Name = "Bier", SortOrder = 0 };

    [TestInitialize]
    public void Setup()
    {
        _products = Substitute.For<IProductRepository>();
        _categories = Substitute.For<IProductCategoryRepository>();
        _blobs = Substitute.For<IBlobStorageAgent>();
        _audit = Substitute.For<IAuditLog>();
        _categories.GetById(_beer.Id).Returns(_beer);
        _categories.GetById(Arg.Is<Guid>(id => id != _beer.Id)).ThrowsAsync(new NotFoundException("no"));
    }

    [TestMethod]
    public async Task CreateProduct_WithCategory_ReturnsItsName()
    {
        var sut = new CreateProductHandler(_products, _categories, _audit);

        var dto = await sut.Handle(new CreateProductCommand(new ProductCreateDto { Name = "Pils", Price = 1m, Stock = 1, CategoryId = _beer.Id }),
            CancellationToken.None);

        dto.CategoryId.Should().Be(_beer.Id);
        dto.CategoryName.Should().Be("Bier");
        await _products.Received(1).Create(Arg.Is<Product>(p => p.CategoryId == _beer.Id));
    }

    [TestMethod]
    public async Task CreateProduct_UnknownCategory_ThrowsArgumentException()
    {
        var sut = new CreateProductHandler(_products, _categories, _audit);

        var act = () => sut.Handle(new CreateProductCommand(new ProductCreateDto { Name = "Pils", Price = 1m, Stock = 1, CategoryId = Guid.NewGuid() }),
            CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
        await _products.DidNotReceiveWithAnyArgs().Create(default!);
    }

    [TestMethod]
    public async Task UpdateProduct_CategoryNullKeeps_EmptyClears()
    {
        var existing = new Product { Name = "Pils", CategoryId = _beer.Id, Category = _beer };
        _products.GetById(existing.Id).Returns(existing);
        var sut = new UpdateProductHandler(_products, _categories, _audit);

        await sut.Handle(new UpdateProductCommand(existing.Id, new ProductUpdateDto { Id = existing.Id, Name = "Pils", Price = 1m }), CancellationToken.None);
        existing.CategoryId.Should().Be(_beer.Id);

        await sut.Handle(new UpdateProductCommand(existing.Id, new ProductUpdateDto { Id = existing.Id, Name = "Pils", Price = 1m, CategoryId = Guid.Empty }),
            CancellationToken.None);
        existing.CategoryId.Should().BeNull();
        await _audit.Received().RecordAsync(Arg.Is<AuditRecord>(r => r.Action == AuditActions.ProductUpdated), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task DeleteProduct_DeletesThePictureBlob()
    {
        var product = new Product { Name = "Pils", Image = new ProductImage { FileName = "pils.jpg" } };
        _products.GetById(product.Id).Returns(product);

        await new DeleteProductHandler(_products, _blobs, _audit).Handle(new DeleteProductCommand(product.Id), CancellationToken.None);

        await _blobs.Received(1).DeleteFileToBlobAsync("pils.jpg");
    }

    [TestMethod]
    public async Task UpdateImage_UploadsSquareJpeg_ReplacesAndDeletesTheOldBlob()
    {
        var product = new Product { Name = "Pils" };
        _products.GetById(product.Id).Returns(product);
        _products.ReplaceImage(product.Id, Arg.Any<ProductImage>()).Returns(new ProductImage { FileName = "old.jpg" });
        _blobs.UploadFileToBlobAsync(default!, default!, default!).ReturnsForAnyArgs(ci =>
            new BlobStorageItem { FileName = ci.ArgAt<string>(0), ContentType = ci.ArgAt<string>(1) });
        using var png = new MemoryStream();
        using (var image = new Image<Rgba32>(900, 600)) await image.SaveAsPngAsync(png);
        png.Position = 0;
        var sut = new UpdateProductImageHandler(_products, Substitute.For<IGlobalSettingRepository>(), _blobs, _audit);

        var dto = await sut.Handle(new UpdateProductImageCommand(product.Id, png, "image/png"), CancellationToken.None);

        dto.ImageUrl.Should().StartWith("/api/v1/blob/product/image/");
        await _blobs.Received(1).UploadFileToBlobAsync(Arg.Is<string>(n => n.EndsWith(".jpg")), "image/jpeg", Arg.Any<Stream>());
        await _blobs.Received(1).DeleteFileToBlobAsync("old.jpg");
        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r => r.Action == AuditActions.ProductImageUpdated), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task UpdateImage_Heic_ThrowsBeforeUploading()
    {
        var product = new Product { Name = "Pils" };
        _products.GetById(product.Id).Returns(product);
        var sut = new UpdateProductImageHandler(_products, Substitute.For<IGlobalSettingRepository>(), _blobs, _audit);

        using var image = new MemoryStream([1, 2, 3]);
        var act = () => sut.Handle(new UpdateProductImageCommand(product.Id, image, "image/heic"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
        await _blobs.DidNotReceiveWithAnyArgs().UploadFileToBlobAsync(default!, default!, default!);
    }

    [TestMethod]
    public async Task DeleteImage_WithoutPicture_DoesNothing_WithPicture_DeletesBlob()
    {
        var without = new Product { Name = "A" };
        var with = new Product { Name = "B", ImageId = Guid.NewGuid() };
        _products.GetById(without.Id).Returns(without);
        _products.GetById(with.Id).Returns(with);
        _products.ReplaceImage(with.Id, null).Returns(new ProductImage { FileName = "b.jpg" });
        var sut = new DeleteProductImageHandler(_products, _blobs, _audit);

        await sut.Handle(new DeleteProductImageCommand(without.Id), CancellationToken.None);
        await _products.DidNotReceive().ReplaceImage(without.Id, Arg.Any<ProductImage?>());

        await sut.Handle(new DeleteProductImageCommand(with.Id), CancellationToken.None);
        await _blobs.Received(1).DeleteFileToBlobAsync("b.jpg");
    }

    [TestMethod]
    public async Task CreateCategory_TrimsName_RejectsEmptyOrTooLong()
    {
        var sut = new CreateProductCategoryHandler(_categories, _audit);

        var dto = await sut.Handle(new CreateProductCategoryCommand("  Snacks "), CancellationToken.None);
        dto.Name.Should().Be("Snacks");
        await _categories.Received(1).Create(Arg.Is<ProductCategory>(c => c.Name == "Snacks"));

        await sut.Invoking(s => s.Handle(new CreateProductCategoryCommand(" "), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
        await sut.Invoking(s => s.Handle(new CreateProductCategoryCommand(new string('x', 51)), CancellationToken.None).AsTask())
            .Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task RenameCategory_SameName_SavesNothing()
    {
        var sut = new UpdateProductCategoryHandler(_categories, _audit);

        await sut.Handle(new UpdateProductCategoryCommand(_beer.Id, "Bier"), CancellationToken.None);
        await _categories.DidNotReceiveWithAnyArgs().Update(default!);

        await sut.Handle(new UpdateProductCategoryCommand(_beer.Id, "Speciaalbier"), CancellationToken.None);
        await _categories.Received(1).Update(Arg.Is<ProductCategory>(c => c.Name == "Speciaalbier"));
        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r => r.Action == AuditActions.ProductCategoryUpdated), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task ReorderCategories_AuditsOnlyAChange()
    {
        var soft = new ProductCategory { Name = "Fris", SortOrder = 1 };
        _categories.GetAll().Returns([_beer, soft], [soft, _beer]);
        var sut = new ReorderProductCategoriesHandler(_categories, _audit);

        var result = await sut.Handle(new ReorderProductCategoriesCommand([soft.Id, _beer.Id]), CancellationToken.None);

        result.Select(c => c.Name).Should().Equal("Fris", "Bier");
        await _categories.Received(1).Reorder(Arg.Is<IReadOnlyList<Guid>>(ids => ids[0] == soft.Id));
        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r => r.Action == AuditActions.ProductCategoriesReordered), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task DeleteCategory_DeletesAndAudits_UnknownThrowsNotFound()
    {
        var sut = new DeleteProductCategoryHandler(_categories, _audit);

        await sut.Handle(new DeleteProductCategoryCommand(_beer.Id), CancellationToken.None);
        await _categories.Received(1).Delete(_beer.Id);
        await _audit.Received(1).RecordAsync(Arg.Is<AuditRecord>(r => r.Action == AuditActions.ProductCategoryDeleted), Arg.Any<CancellationToken>());

        await sut.Invoking(s => s.Handle(new DeleteProductCategoryCommand(Guid.NewGuid()), CancellationToken.None).AsTask())
            .Should().ThrowAsync<NotFoundException>();
    }
}
