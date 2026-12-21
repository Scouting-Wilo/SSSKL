using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.Orders.Queries.GetOrderInitialize;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Orders;

[TestClass]
public class GetOrderInitializeHandlerTests
{
    [TestMethod]
    public async Task Handle_ReturnsAvailableProductsAndAllUsers()
    {
        // Arrange
        var products = Substitute.For<IProductRepository>();
        var users = Substitute.For<IApplicationUserRepository>();
        var product = new Product { Id = Guid.NewGuid(), Name = "P1", Stock = 3, Price = 1.5m };
        var user = new ApplicationUser { Id = "u1", UserName = "un1", Name = "Jan", Surname = "Jansen" };
        products.GetAllAvailable().Returns(new List<Product> { product });
        users.GetAll().Returns(new List<ApplicationUser> { user });
        var sut = new GetOrderInitializeHandler(products, users, Substitute.For<IProductUserStatRepository>(), Substitute.For<IProductCategoryRepository>(), Substitute.For<IGlobalSettingRepository>());

        // Act
        var result = await sut.Handle(new GetOrderInitializeQuery(), CancellationToken.None);

        // Assert
        result.Products.Should().ContainSingle().Which.Should().BeEquivalentTo(new { product.Id, product.Name, product.Stock, product.Price });
        result.Users.Should().ContainSingle().Which.Should().BeEquivalentTo(new { user.Id, user.FullName, ProfilePictureUrl = default(string?) });
    }

    [TestMethod]
    public async Task Handle_UserWithProfileImage_ReturnsProfilePictureUrl()
    {
        // Arrange
        var products = Substitute.For<IProductRepository>();
        var users = Substitute.For<IApplicationUserRepository>();
        var imageId = Guid.NewGuid();
        var user = new ApplicationUser { Id = "u1", UserName = "un1", Name = "Jan", Surname = "Jansen", ProfileImageId = imageId };
        products.GetAllAvailable().Returns(new List<Product>());
        users.GetAll().Returns(new List<ApplicationUser> { user });
        var sut = new GetOrderInitializeHandler(products, users, Substitute.For<IProductUserStatRepository>(), Substitute.For<IProductCategoryRepository>(), Substitute.For<IGlobalSettingRepository>());

        // Act
        var result = await sut.Handle(new GetOrderInitializeQuery(), CancellationToken.None);

        // Assert
        result.Users.Should().ContainSingle().Which.ProfilePictureUrl.Should().Be($"/api/v1/blob/profilepicture/image/{imageId}");
    }

    [TestMethod]
    public async Task Handle_MarksTrackedProductsAtOrBelowTheThresholdAsLowStock()
    {
        // Arrange
        var products = Substitute.For<IProductRepository>();
        var users = Substitute.For<IApplicationUserRepository>();
        var settings = Substitute.For<IGlobalSettingRepository>();
        var low = new Product { Id = Guid.NewGuid(), Name = "Bier", Stock = 3, Price = 1m };
        var plenty = new Product { Id = Guid.NewGuid(), Name = "Cola", Stock = 20, Price = 1m };
        var untracked = new Product { Id = Guid.NewGuid(), Name = "Chips", Stock = 0, Price = 1m, TrackStock = false };
        products.GetAllAvailable().Returns(new List<Product> { low, plenty, untracked });
        users.GetAll().Returns(new List<ApplicationUser>());
        settings.GetByKey(GlobalSettingsKeys.LowStockThreshold).Returns(new GlobalSetting { Key = GlobalSettingsKeys.LowStockThreshold, Value = "3" });
        var sut = new GetOrderInitializeHandler(products, users, Substitute.For<IProductUserStatRepository>(), Substitute.For<IProductCategoryRepository>(), settings);

        // Act
        var result = await sut.Handle(new GetOrderInitializeQuery(), CancellationToken.None);

        // Assert
        result.Products.Single(p => p.Id == low.Id).IsLowStock.Should().BeTrue();
        result.Products.Single(p => p.Id == plenty.Id).IsLowStock.Should().BeFalse();
        result.Products.Single(p => p.Id == untracked.Id).IsLowStock.Should().BeFalse();
    }
}
