using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using SSSKL.Application.Test.Util;
using SSSKL.Application.Features.Leaderboards.Queries.GetLeaderboard;
using SSSKL.Application.Features.Users;
using SSSKL.Application.Features.Users.Commands.DeleteProfilePicture;
using SSSKL.Application.Features.Users.Commands.DeleteUser;
using SSSKL.Application.Features.Users.Commands.StripProfilePictureMetadata;
using SSSKL.Application.Features.Users.Commands.UpdateProfilePicture;
using SSSKL.Application.Features.Users.Commands.UpdateUser;
using SSSKL.Application.Features.Users.Queries.GetUserDetails;
using SSSKL.Application.Features.Users.Queries.GetUserProfile;
using SSSKL.Application.Features.Users.Queries.GetUsers;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Users;

[TestClass]
public class UserHandlerTests
{
    private IApplicationUserRepository _mockUserRepository = null!;
    private IProductRepository _mockProductRepository = null!;
    private IProductUserStatRepository _mockProductUserStatRepository = null!;
    private IOrderRepository _mockOrderRepository = null!;
    private IMemoryCache _cache = null!;
    private UserManager<ApplicationUser> _fakeUserManager = null!;
    private IBlobStorageAgent _mockBlobAgent = null!;
    private IUserImageRepository _mockUserImageRepository = null!;
    private IAdminAlerts _adminAlerts = null!;
    private IUserNotifier _userNotifier = null!;
    private IMemberEmailSender _memberEmail = null!;
    private IRoleRepository _mockRoleRepository = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        _mockUserRepository = Substitute.For<IApplicationUserRepository>();
        _mockProductRepository = Substitute.For<IProductRepository>();
        _mockProductUserStatRepository = Substitute.For<IProductUserStatRepository>();
        _mockOrderRepository = Substitute.For<IOrderRepository>();
        _cache = new MemoryCache(new MemoryCacheOptions());

        // Create a very lightweight fake UserManager by providing a fake store and dependencies
        var store = Substitute.For<IUserStore<ApplicationUser>>();
        var options = Options.Create(new IdentityOptions());
        var pwdHasher = Substitute.For<IPasswordHasher<ApplicationUser>>();
        var userValidators = new List<IUserValidator<ApplicationUser>>();
        var pwdValidators = new List<IPasswordValidator<ApplicationUser>>();
        var lookupNormalizer = Substitute.For<ILookupNormalizer>();
        var describer = new IdentityErrorDescriber();
        var services = Substitute.For<IServiceProvider>();
        var umLogger = Substitute.For<ILogger<UserManager<ApplicationUser>>>();

        _fakeUserManager = new FakeUserManager(store, options, pwdHasher, userValidators, pwdValidators, lookupNormalizer, describer, services, umLogger);
        _mockBlobAgent = Substitute.For<IBlobStorageAgent>();
        
        _mockUserImageRepository = Substitute.For<IUserImageRepository>();
        _adminAlerts = Substitute.For<IAdminAlerts>();
        _userNotifier = Substitute.For<IUserNotifier>();
        _memberEmail = Substitute.For<IMemberEmailSender>();
        _mockRoleRepository = Substitute.For<IRoleRepository>();
        _mockRoleRepository.GetUserIdsInRoles(Arg.Any<IEnumerable<string>>()).Returns(new List<string>());
        _mockRoleRepository.GetRoleNamesByUserIds(Arg.Any<IEnumerable<string>>()).Returns(new Dictionary<string, IReadOnlyList<string>>());


        // Like the real repository, look users up in the same store as the UserManager and throw when missing
        _mockUserRepository.GetById(Arg.Any<string>()).Returns(ci =>
            ((FakeUserManager)_fakeUserManager).FindByIdFunc(ci.Arg<string>()).Result is { } user
                ? Task.FromResult(user)
                : Task.FromException<ApplicationUser>(new NotFoundException("ApplicationUser not found")));
    }

    // The tests below were written against ApplicationUserService; these helpers send the same calls to the handlers.

    private async Task<IReadOnlyList<LeaderboardEntryDto>> Leaderboard(Guid productId, LeaderboardPeriod period) =>
        await new GetLeaderboardHandler(_mockProductRepository, _mockProductUserStatRepository, _mockOrderRepository, _mockUserRepository, _cache)
            .Handle(new GetLeaderboardQuery(productId, period), CancellationToken.None);

    private Task<IReadOnlyList<LeaderboardEntryDto>> GetAllLeaderboard(Guid productId) => Leaderboard(productId, LeaderboardPeriod.All);
    private Task<IReadOnlyList<LeaderboardEntryDto>> GetMonthlyLeaderboard(Guid productId) => Leaderboard(productId, LeaderboardPeriod.Monthly);
    private Task<IReadOnlyList<LeaderboardEntryDto>> Get12HourlyLeaderboard(Guid productId) => Leaderboard(productId, LeaderboardPeriod.TwelveHours);
    private Task<IReadOnlyList<LeaderboardEntryDto>> Get12HourlyLiveLeaderboard(Guid productId) => Leaderboard(productId, LeaderboardPeriod.TwelveHoursLive);

    private async Task<ApplicationUserDetailedDto> UpdateUser(string id, ApplicationUserUpdateDto dto) =>
        await new UpdateUserHandler(_mockUserRepository, _fakeUserManager, Substitute.For<IAuditLog>(), _adminAlerts, _userNotifier, _memberEmail, NullLogger<UpdateUserHandler>.Instance)
            .Handle(new UpdateUserCommand(UserReference.ById(id), dto, null, IsAdmin: true), CancellationToken.None);

    private async Task DeleteUser(string id, bool selfService = false) =>
        await new DeleteUserHandler(_mockUserRepository, _fakeUserManager, _mockUserImageRepository, _mockBlobAgent, Substitute.For<IAuditLog>(), _adminAlerts)
            .Handle(new DeleteUserCommand(UserReference.ById(id), selfService), CancellationToken.None);

    private Task<IList<string>> GetUserRoles(string id) => new UserRoleProvider(_mockRoleRepository, _mockUserRepository).GetRoles(id);

    private async Task<PaginationObject<ApplicationUserDto>> GetUsers(int skip, int take, bool forAdmin = false) =>
        await new GetUsersHandler(_mockUserRepository, _mockRoleRepository).Handle(new GetUsersQuery(skip, take, forAdmin), CancellationToken.None);

    private async Task UpdateProfilePictureAsync(string userId, Stream stream) =>
        await new UpdateProfilePictureHandler(_mockUserRepository, _fakeUserManager, _mockUserImageRepository, _mockBlobAgent)
            .Handle(new UpdateProfilePictureCommand(UserReference.ById(userId), stream), CancellationToken.None);

    private async Task DeleteProfilePictureAsync(string userId) =>
        await new DeleteProfilePictureHandler(_mockUserRepository, _fakeUserManager, _mockUserImageRepository, _mockBlobAgent)
            .Handle(new DeleteProfilePictureCommand(UserReference.ById(userId)), CancellationToken.None);

    #region User lookup Tests

    [TestMethod]
    public async Task GetUserProfile_WithValidId_ReturnsProfile()
    {
        // Arrange
        var userId = "user-123";
        var expectedUser = CreateApplicationUser(userId);
        _mockUserRepository.GetById(userId).Returns(expectedUser);
        var sut = new GetUserProfileHandler(_mockUserRepository);

        // Act
        var result = await sut.Handle(new GetUserProfileQuery(userId), CancellationToken.None);

        // Assert
        result.Should().BeEquivalentTo(expectedUser.ToDto());
        await _mockUserRepository.Received(1).GetById(userId);
    }

    [TestMethod]
    public async Task GetUserProfile_WithInvalidId_PropagatesNotFoundException()
    {
        // Arrange
        var userId = "non-existent-id";
        _mockUserRepository.GetById(userId).Returns(Task.FromException<ApplicationUser>(new NotFoundException("User not found")));
        var sut = new GetUserProfileHandler(_mockUserRepository);

        // Act
        Func<Task> action = async () => await sut.Handle(new GetUserProfileQuery(userId), CancellationToken.None);

        // Assert
        await action.Should().ThrowAsync<NotFoundException>().WithMessage("User not found");
    }

    [TestMethod]
    public async Task GetUserDetails_ByUsername_ReturnsUserWithRoles()
    {
        // Arrange
        var username = "testuser";
        var expectedUser = CreateApplicationUser("user-123", username);
        _mockUserRepository.GetByUsername(username).Returns(expectedUser);
        var roleProvider = Substitute.For<IUserRoleProvider>();
        roleProvider.GetRoles("user-123").Returns(new List<string> { Roles.User });
        var sut = new GetUserDetailsHandler(_mockUserRepository, roleProvider);

        // Act
        var result = await sut.Handle(new GetUserDetailsQuery(UserReference.ByUsername(username)), CancellationToken.None);

        // Assert
        result.Id.Should().Be("user-123");
        result.UserName.Should().Be(username);
        result.Email.Should().Be(expectedUser.Email);
        result.Roles.Should().Equal(Roles.User);
    }

    [TestMethod]
    public async Task GetUserDetails_WithInvalidUsername_PropagatesNotFoundException()
    {
        // Arrange
        var username = "non-existent-user";
        _mockUserRepository.GetByUsername(username).Returns(Task.FromException<ApplicationUser>(new NotFoundException("User not found")));
        var sut = new GetUserDetailsHandler(_mockUserRepository, Substitute.For<IUserRoleProvider>());

        // Act
        Func<Task> action = async () => await sut.Handle(new GetUserDetailsQuery(UserReference.ByUsername(username)), CancellationToken.None);

        // Assert
        await action.Should().ThrowAsync<NotFoundException>().WithMessage("User not found");
    }

    [TestMethod]
    public async Task UpdateUser_AsNonOwnerNonAdmin_ThrowsUnauthorized()
    {
        // Arrange
        var existing = CreateApplicationUser("user1", "owner");
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        var sut = new UpdateUserHandler(_mockUserRepository, _fakeUserManager, Substitute.For<IAuditLog>(), _adminAlerts, _userNotifier, _memberEmail, NullLogger<UpdateUserHandler>.Instance);

        // Act
        Func<Task> act = async () => await sut.Handle(new UpdateUserCommand(UserReference.ById("user1"), new ApplicationUserUpdateDto { Name = "x" }, "someone-else", IsAdmin: false), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task UpdateUser_AsOwner_UpdatesProfile()
    {
        // Arrange
        var existing = CreateApplicationUser("user1", "owner");
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        var sut = new UpdateUserHandler(_mockUserRepository, _fakeUserManager, Substitute.For<IAuditLog>(), _adminAlerts, _userNotifier, _memberEmail, NullLogger<UpdateUserHandler>.Instance);

        // Act
        var result = await sut.Handle(new UpdateUserCommand(UserReference.ById("user1"), new ApplicationUserUpdateDto { Name = "Nieuw" }, "OWNER", IsAdmin: false), CancellationToken.None);

        // Assert
        result.Name.Should().Be("Nieuw");
    }

    #endregion

    #region GetAllLeaderboard Tests

    [TestMethod]
    public async Task GetAllLeaderboard_WithValidProductId_ReturnsLeaderboard()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");
        var stats = CreateProductUserStats(productId);
        
        _mockProductRepository.GetById(productId).Returns(product);
        _mockProductUserStatRepository.GetAllForProduct(productId).Returns(stats);

        // Act
        var result = await GetAllLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(2); // Only users with orders for this product should be included
        resultList[0].Position.Should().Be(1);
        resultList[0].Amount.Should().Be(5); // User1 has 5 orders for this product
        resultList[0].ProductName.Should().Be("Test Product");
        resultList[0].FullName.Should().Be("Test1 U"); // Name + first letter of surname
        
        resultList[1].Position.Should().Be(2);
        resultList[1].Amount.Should().Be(3); // User2 has 3 orders for this product
        
        await _mockProductRepository.Received(1).GetById(productId);
        await _mockProductUserStatRepository.Received(1).GetAllForProduct(productId);
    }

    [TestMethod]
    public async Task GetAllLeaderboard_WithOverflowAmount_HandlesOverflow()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");
        
        // Simulate a cached stat row where the amount is already saturated at int.MaxValue
        var user = CreateApplicationUser("user-1", "user1", "Test1", "User1");
        var stat = new ProductUserStat
        {
            UserId = user.Id,
            User = user,
            ProductId = productId,
            TotalAmount = int.MaxValue
        };
        
        _mockProductRepository.GetById(productId).Returns(product);
        _mockProductUserStatRepository.GetAllForProduct(productId).Returns(new List<ProductUserStat> { stat });

        // Act
        var result = await GetAllLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(1);
        resultList[0].Amount.Should().Be(int.MaxValue);
        resultList[0].Position.Should().Be(1);
        
        await _mockProductRepository.Received(1).GetById(productId);
        await _mockProductUserStatRepository.Received(1).GetAllForProduct(productId);
    }

    [TestMethod]
    public async Task GetAllLeaderboard_WithNoQualifyingOrders_ReturnsEmptyList()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");
        
        _mockProductRepository.GetById(productId).Returns(product);
        _mockProductUserStatRepository.GetAllForProduct(productId).Returns(new List<ProductUserStat>());

        // Act
        var result = await GetAllLeaderboard(productId);

        // Assert
        result.Should().BeEmpty();
        await _mockProductRepository.Received(1).GetById(productId);
        await _mockProductUserStatRepository.Received(1).GetAllForProduct(productId);
    }

    #endregion

    #region GetMonthlyLeaderboard Tests

    [TestMethod]
    public async Task GetMonthlyLeaderboard_WithValidProductId_ReturnsMonthlyLeaderboard()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");

        var user1 = CreateApplicationUser("user-1", "user1", "Test1", "User1");
        var user2 = CreateApplicationUser("user-2", "user2", "Test2", "User2");

        var aggregates = new List<OrderAggregate>
        {
            new OrderAggregate(user1.Id, 5),
            new OrderAggregate(user2.Id, 3)
        };

        _mockProductRepository.GetById(productId).Returns(product);
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), Arg.Any<DateTime?>(), null).Returns(aggregates);
        _mockUserRepository.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { user1, user2 });

        // Act
        var result = await GetMonthlyLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(2);
        resultList[0].Position.Should().Be(1);
        resultList[0].Amount.Should().Be(5);
        resultList[1].Position.Should().Be(2);
        resultList[1].Amount.Should().Be(3);

        await _mockProductRepository.Received(1).GetById(productId);
    }

    [TestMethod]
    public async Task GetMonthlyLeaderboard_WithOverflowAmount_HandlesOverflow()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");
        var user = CreateApplicationUser("user-1", "user1", "Test1", "User1");

        // SQL-side sum uses long, so an over-int totals is represented exactly here
        var aggregates = new List<OrderAggregate> { new OrderAggregate(user.Id, (long)int.MaxValue * 2) };

        _mockProductRepository.GetById(productId).Returns(product);
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), Arg.Any<DateTime?>(), null).Returns(aggregates);
        _mockUserRepository.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { user });

        // Act
        var result = await GetMonthlyLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(1);
        resultList[0].Amount.Should().Be(int.MaxValue); // Amount should be capped at int.MaxValue
        resultList[0].Position.Should().Be(1);
    }

    [TestMethod]
    public async Task GetMonthlyLeaderboard_WithNoQualifyingOrders_ReturnsEmptyList()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");

        _mockProductRepository.GetById(productId).Returns(product);
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), Arg.Any<DateTime?>(), null).Returns(new List<OrderAggregate>());

        // Act
        var result = await GetMonthlyLeaderboard(productId);

        // Assert
        result.Should().BeEmpty();
        await _mockProductRepository.Received(1).GetById(productId);
    }

    #endregion

    #region Get12HourlyLeaderboard Tests

    [TestMethod]
    public async Task Get12HourlyLeaderboard_WithValidProductId_Returns12HourLeaderboard()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");

        var user1 = CreateApplicationUser("user-1", "user1", "Test1", "User1");
        var user2 = CreateApplicationUser("user-2", "user2", "Test2", "User2");

        var aggregates = new List<OrderAggregate>
        {
            new OrderAggregate(user1.Id, 5),
            new OrderAggregate(user2.Id, 8)
        };

        _mockProductRepository.GetById(productId).Returns(product);
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), null, null).Returns(aggregates);
        _mockUserRepository.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { user1, user2 });

        // Act
        var result = await Get12HourlyLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(2);
        resultList[0].Position.Should().Be(1);
        resultList[0].Amount.Should().Be(8); // User2 has more orders in the last 12 hours
        resultList[1].Position.Should().Be(2);
        resultList[1].Amount.Should().Be(5);

        await _mockProductRepository.Received(1).GetById(productId);
    }

    [TestMethod]
    public async Task Get12HourlyLeaderboard_WithOverflowAmount_HandlesOverflow()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");
        var user = CreateApplicationUser("user-1", "user1", "Test1", "User1");

        var aggregates = new List<OrderAggregate> { new OrderAggregate(user.Id, (long)int.MaxValue * 2) };

        _mockProductRepository.GetById(productId).Returns(product);
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), null, null).Returns(aggregates);
        _mockUserRepository.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { user });

        // Act
        var result = await Get12HourlyLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(1);
        resultList[0].Amount.Should().Be(int.MaxValue); // Amount should be capped at int.MaxValue
        resultList[0].Position.Should().Be(1);
    }

    [TestMethod]
    public async Task Get12HourlyLeaderboard_WithNoQualifyingOrders_ReturnsEmptyList()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");

        _mockProductRepository.GetById(productId).Returns(product);
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), null, null).Returns(new List<OrderAggregate>());

        // Act
        var result = await Get12HourlyLeaderboard(productId);

        // Assert
        result.Should().BeEmpty();
        await _mockProductRepository.Received(1).GetById(productId);
    }

    #endregion

    #region Get12HourlyLiveLeaderboard Tests

    [TestMethod]
    public async Task Get12HourlyLiveLeaderboard_WithValidProductId_Returns12HourLiveLeaderboard()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");

        var user1 = CreateApplicationUser("user-1", "user1", "Test1", "User1");
        var user2 = CreateApplicationUser("user-2", "user2", "Test2", "User2");

        var aggregates = new List<OrderAggregate>
        {
            new OrderAggregate(user1.Id, 5),
            new OrderAggregate(user2.Id, 8)
        };

        _mockProductRepository.GetById(productId).Returns(product);
        _mockUserRepository.GetTopActiveUserIds(10).Returns(new List<string> { user1.Id, user2.Id });
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), null, Arg.Any<IEnumerable<string>>()).Returns(aggregates);
        _mockUserRepository.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { user1, user2 });

        // Act
        var result = await Get12HourlyLiveLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(2);
        resultList[0].Position.Should().Be(1);
        resultList[0].Amount.Should().Be(8); // User2 has more orders in the last 12 hours
        resultList[1].Position.Should().Be(2);
        resultList[1].Amount.Should().Be(5);

        await _mockProductRepository.Received(1).GetById(productId);
        await _mockUserRepository.Received(1).GetTopActiveUserIds(10);
    }

    [TestMethod]
    public async Task Get12HourlyLiveLeaderboard_WithOverflowAmount_HandlesOverflow()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");
        var user = CreateApplicationUser("user-1", "user1", "Test1", "User1");

        var aggregates = new List<OrderAggregate> { new OrderAggregate(user.Id, (long)int.MaxValue * 2) };

        _mockProductRepository.GetById(productId).Returns(product);
        _mockUserRepository.GetTopActiveUserIds(10).Returns(new List<string> { user.Id });
        _mockOrderRepository.GetAmountAggregates(productId, Arg.Any<DateTime>(), null, Arg.Any<IEnumerable<string>>()).Returns(aggregates);
        _mockUserRepository.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { user });

        // Act
        var result = await Get12HourlyLiveLeaderboard(productId);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(1);
        resultList[0].Amount.Should().Be(int.MaxValue); // Amount should be capped at int.MaxValue
        resultList[0].Position.Should().Be(1);
    }

    [TestMethod]
    public async Task Get12HourlyLiveLeaderboard_WithNoQualifyingOrders_ReturnsEmptyList()
    {
        // Arrange
        var productId = Guid.NewGuid();
        var product = CreateProduct(productId, "Test Product");

        _mockProductRepository.GetById(productId).Returns(product);
        _mockUserRepository.GetTopActiveUserIds(10).Returns(new List<string>());

        // Act
        var result = await Get12HourlyLiveLeaderboard(productId);

        // Assert
        result.Should().BeEmpty();
        await _mockProductRepository.Received(1).GetById(productId);
        await _mockUserRepository.Received(1).GetTopActiveUserIds(10);
    }

    #endregion

    #region DeterminePositions Tests

    [TestMethod]
    public void DeterminePositions_OrdersEntriesByAmountDescending()
    {
        // Arrange
        var entries = new List<LeaderboardEntryDto>
        {
            new LeaderboardEntryDto { Amount = 5, FullName = "User1", ProductName = "Product" },
            new LeaderboardEntryDto { Amount = 10, FullName = "User2", ProductName = "Product" },
            new LeaderboardEntryDto { Amount = 3, FullName = "User3", ProductName = "Product" }
        };

        // Act
        var result = InvokeDeterminePositions(entries);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(3);
        resultList[0].Amount.Should().Be(10);
        resultList[0].Position.Should().Be(1);
        resultList[1].Amount.Should().Be(5);
        resultList[1].Position.Should().Be(2);
        resultList[2].Amount.Should().Be(3);
        resultList[2].Position.Should().Be(3);
    }

    [TestMethod]
    public void DeterminePositions_HandlesTiedScores()
    {
        // Arrange
        var entries = new List<LeaderboardEntryDto>
        {
            new LeaderboardEntryDto { Amount = 5, FullName = "User1", ProductName = "Product" },
            new LeaderboardEntryDto { Amount = 10, FullName = "User2", ProductName = "Product" },
            new LeaderboardEntryDto { Amount = 5, FullName = "User3", ProductName = "Product" }
        };

        // Act
        var result = InvokeDeterminePositions(entries);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(3);
        resultList[0].Amount.Should().Be(10);
        resultList[0].Position.Should().Be(1);
        resultList[1].Amount.Should().Be(5);
        resultList[1].Position.Should().Be(2);
        resultList[2].Amount.Should().Be(5);
        resultList[2].Position.Should().Be(2); // Same position for tied scores
    }

    [TestMethod]
    public void DeterminePositions_HandlesZeroScores()
    {
        // Arrange
        var entries = new List<LeaderboardEntryDto>
        {
            new LeaderboardEntryDto { Amount = 5, FullName = "User1", ProductName = "Product" },
            new LeaderboardEntryDto { Amount = 0, FullName = "User2", ProductName = "Product" },
            new LeaderboardEntryDto { Amount = 3, FullName = "User3", ProductName = "Product" }
        };

        // Act
        var result = InvokeDeterminePositions(entries);
        var resultList = result.ToList();

        // Assert
        resultList.Should().HaveCount(3);
        resultList[0].Amount.Should().Be(5);
        resultList[0].Position.Should().Be(1);
        resultList[1].Amount.Should().Be(3);
        resultList[1].Position.Should().Be(2);
        resultList[2].Amount.Should().Be(0);
        resultList[2].Position.Should().Be(0); // Zero scores get position 0
    }

    [TestMethod]
    public void DeterminePositions_HandlesEmptyList()
    {
        // Arrange
        var entries = new List<LeaderboardEntryDto>();

        // Act
        var result = InvokeDeterminePositions(entries);

        // Assert
        result.Should().BeEmpty();
    }

    #endregion

    #region Helper Methods

    private static ApplicationUser CreateApplicationUser(
        string id, 
        string username = "testuser", 
        string name = "Test", 
        string surname = "User",
        string email = "test@example.com")
    {
        return new ApplicationUser
        {
            Id = id,
            UserName = username,
            Name = name,
            Surname = surname,
            Email = email,
            PasswordHash = "hashedpassword",
            Saldo = 100m,
            Orders = new List<Order>()
        };
    }

    private static Product CreateProduct(Guid id, string name)
    {
        return new Product
        {
            Id = id,
            Name = name,
            Description = $"Description for {name}",
            Price = 10.0m,
            Stock = 100,
            CreatedOn = DateTime.Now,
            Orders = new List<Order>()
        };
    }

    private static List<ProductUserStat> CreateProductUserStats(Guid productId)
    {
        var user1 = CreateApplicationUser("user-1", "user1", "Test1", "User1");
        var user2 = CreateApplicationUser("user-2", "user2", "Test2", "User2");

        return new List<ProductUserStat>
        {
            new ProductUserStat { UserId = user1.Id, User = user1, ProductId = productId, TotalAmount = 5 },
            new ProductUserStat { UserId = user2.Id, User = user2, ProductId = productId, TotalAmount = 3 }
        };
    }



    // Helper method to invoke private DeterminePositions method using reflection
    private static IEnumerable<LeaderboardEntryDto> InvokeDeterminePositions(IEnumerable<LeaderboardEntryDto> entries)
    {
        var methodInfo = typeof(GetLeaderboardHandler).GetMethod(
            "DeterminePositions", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        
        return (IEnumerable<LeaderboardEntryDto>)methodInfo!.Invoke(null, new object[] { entries })!;
    }

    #endregion

    [TestMethod]
    public async Task UpdateUser_WhenUserNotFound_ThrowsNotFound()
    {
        var id = "missing";
        // configure fake to return null
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = (uid) => Task.FromResult<ApplicationUser?>(null);

        var dto = new ApplicationUserUpdateDto { UserName = "x" };

        Func<Task> act = async () => await UpdateUser(id, dto);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task UpdateUser_WhenSetUserNameFails_ThrowsInvalidOperation()
    {
        var id = "user1";
        var existing = CreateApplicationUser(id, "old");
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = (uid) => Task.FromResult<ApplicationUser?>(existing);
        ((FakeUserManager)_fakeUserManager).SetUserNameFunc = (user, name) => Task.FromResult(IdentityResult.Failed(new IdentityError { Description = "Invalid" }));

        var dto = new ApplicationUserUpdateDto { UserName = "new" };

        Func<Task> act = async () => await UpdateUser(id, dto);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task UpdateUser_WhenValid_UpdatesAndReturnsUser()
    {
        var id = "user1";
        var existing = CreateApplicationUser(id, "old", "Test", "User", "old@example.com");
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = (uid) => Task.FromResult<ApplicationUser?>(existing);
        ((FakeUserManager)_fakeUserManager).SetUserNameFunc = (user, name) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).SetEmailFunc = (user, email) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).SetPhoneFunc = (user, phone) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).UpdateFunc = (user) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).GeneratePasswordResetTokenFunc = (user) => Task.FromResult("token");
        ((FakeUserManager)_fakeUserManager).ResetPasswordFunc = (user, token, pwd) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = (uid) => Task.FromResult<ApplicationUser?>(existing);

        var dto = new ApplicationUserUpdateDto { UserName = "newname", Email = "new@example.com", PhoneNumber = "123", Name = "New", Surname = "Name", Password = "newpass" };

        var result = await UpdateUser(id, dto);

        result.Should().NotBeNull();
        result.UserName.Should().Be("newname");
        result.Email.Should().Be("new@example.com");
        result.PhoneNumber.Should().Be("123");
        result.Name.Should().Be("New");
        result.Surname.Should().Be("Name");
    }

    [TestMethod]
    public async Task UpdateUser_WhenDescriptionProvided_UpdatesDescription()
    {
        var id = "user1";
        var existing = CreateApplicationUser(id, "old", "Test", "User", "old@example.com");
        existing.Description = "Old Description";
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = (uid) => Task.FromResult<ApplicationUser?>(existing);
        ((FakeUserManager)_fakeUserManager).UpdateFunc = (user) => Task.FromResult(IdentityResult.Success);

        var dto = new ApplicationUserUpdateDto { Description = "New Description" };

        var result = await UpdateUser(id, dto);

        result.Should().NotBeNull();
        result.Description.Should().Be("New Description");
    }

    [TestMethod]
    public async Task DeleteUser_WhenUserNotFound_ThrowsNotFound()
    {
        var id = "missing";
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(null);

        Func<Task> act = async () => await DeleteUser(id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task DeleteUser_ArchivesInsteadOfDeleting()
    {
        var id = "user1";
        var user = CreateApplicationUser(id);
        var deleteInvoked = false;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        ((FakeUserManager)_fakeUserManager).DeleteFunc = _ =>
        {
            deleteInvoked = true;
            return Task.FromResult(IdentityResult.Success);
        };

        await DeleteUser(id);

        deleteInvoked.Should().BeFalse();
        await _mockUserRepository.Received(1).Archive(id, Arg.Is<string>(n => n.StartsWith("archived-")), Arg.Any<DateTime>());
    }

    [TestMethod]
    public async Task DeleteUser_SelfServiceWithSaldo_IsRefusedWithConflict()
    {
        var user = CreateApplicationUser("user1");
        user.Saldo = -2.5m;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);

        Func<Task> act = async () => await DeleteUser("user1", selfService: true);

        (await act.Should().ThrowAsync<ConflictException>()).Which.Message
            .Should().Be("Je saldo moet op € 0,00 staan voordat je je account kunt verwijderen.");
        await _mockUserRepository.DidNotReceive().Archive(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>());
    }

    [TestMethod]
    public async Task DeleteUser_SelfServiceWithZeroSaldo_Archives()
    {
        var user = CreateApplicationUser("user1");
        user.Saldo = 0m;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);

        await DeleteUser("user1", selfService: true);

        await _mockUserRepository.Received(1).Archive("user1", Arg.Any<string>(), Arg.Any<DateTime>());
    }

    [TestMethod]
    public async Task DeleteUser_ByAdmin_ArchivesWhateverTheSaldo()
    {
        var user = CreateApplicationUser("user1");
        user.Saldo = -40m;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);

        await DeleteUser("user1");

        await _mockUserRepository.Received(1).Archive("user1", Arg.Any<string>(), Arg.Any<DateTime>());
    }

    [TestMethod]
    public async Task DeleteUser_RemovesTheProfilePictureBlob()
    {
        var user = CreateApplicationUser("user1");
        var image = new UserImage { Id = Guid.NewGuid(), FileName = "pic.png" };
        user.ProfileImageId = image.Id;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        _mockUserImageRepository.GetById(image.Id).Returns(image);

        await DeleteUser("user1");

        await _mockBlobAgent.Received(1).DeleteFileToBlobAsync("pic.png");
        await _mockUserImageRepository.Received(1).Delete(image);
    }

    [TestMethod]
    public async Task DeleteUser_PendingWithoutHistory_DeletesForGood()
    {
        var user = CreateApplicationUser("user1");
        var deleted = false;
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(new List<string> { Roles.Guest });
        fake.DeleteFunc = _ =>
        {
            deleted = true;
            return Task.FromResult(IdentityResult.Success);
        };
        _mockUserRepository.HasHistory("user1").Returns(false);

        await DeleteUser("user1");

        deleted.Should().BeTrue();
        await _mockUserRepository.DidNotReceive().Archive(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>());
        await _adminAlerts.DidNotReceiveWithAnyArgs().MemberDeletedAsync(default!, default);
    }

    [TestMethod]
    public async Task DeleteUser_PendingWithHistory_Archives()
    {
        var user = CreateApplicationUser("user1");
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(new List<string> { Roles.Guest });
        _mockUserRepository.HasHistory("user1").Returns(true);

        await DeleteUser("user1");

        await _mockUserRepository.Received(1).Archive("user1", Arg.Any<string>(), Arg.Any<DateTime>());
    }

    [TestMethod]
    public async Task DeleteUser_ApprovedMember_ArchivesWithoutCheckingHistory()
    {
        var user = CreateApplicationUser("user1");
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(new List<string> { Roles.Guest, Roles.User });

        await DeleteUser("user1");

        await _mockUserRepository.DidNotReceive().HasHistory(Arg.Any<string>());
        await _mockUserRepository.Received(1).Archive("user1", Arg.Any<string>(), Arg.Any<DateTime>());
    }

    [TestMethod]
    public async Task DeleteUser_AlreadyArchived_IsAConflict()
    {
        var user = CreateApplicationUser("user1");
        user.ArchivedOn = DateTime.UtcNow;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);

        Func<Task> act = async () => await DeleteUser("user1");

        await act.Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    public async Task UpdateUser_WhenRolesProvided_UpdatesRoles()
    {
        var id = "user1";
        var existing = CreateApplicationUser(id, "user1", "Test", "User", "test@example.com");
        var oldRoles = new List<string> { "OldRole" };
        var newRoles = new List<string> { "Admin", "Moderator" };

        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        ((FakeUserManager)_fakeUserManager).GetRolesFunc = _ => Task.FromResult<IList<string>>(oldRoles);
        ((FakeUserManager)_fakeUserManager).RemoveFromRolesFunc = (_, roles) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).AddToRolesFunc = (_, roles) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).UpdateFunc = _ => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);

        var dto = new ApplicationUserUpdateDto { Roles = newRoles };

        var result = await UpdateUser(id, dto);

        result.Should().NotBeNull();
    }

    [TestMethod]
    public async Task UpdateUser_WhenRoleRemovalFails_ThrowsInvalidOperation()
    {
        var id = "user1";
        var existing = CreateApplicationUser(id);
        var oldRoles = new List<string> { "OldRole" };
        var newRoles = new List<string> { "Admin" };

        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        ((FakeUserManager)_fakeUserManager).GetRolesFunc = _ => Task.FromResult<IList<string>>(oldRoles);
        ((FakeUserManager)_fakeUserManager).RemoveFromRolesFunc = (_, roles) => Task.FromResult(IdentityResult.Failed(new IdentityError { Description = "Cannot remove role" }));

        var dto = new ApplicationUserUpdateDto { Roles = newRoles };

        Func<Task> act = async () => await UpdateUser(id, dto);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task UpdateUser_WhenRoleAdditionFails_ThrowsInvalidOperation()
    {
        var id = "user1";
        var existing = CreateApplicationUser(id);
        var oldRoles = new List<string> { "OldRole" };
        var newRoles = new List<string> { "Admin" };

        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        ((FakeUserManager)_fakeUserManager).GetRolesFunc = _ => Task.FromResult<IList<string>>(oldRoles);
        ((FakeUserManager)_fakeUserManager).RemoveFromRolesFunc = (_, roles) => Task.FromResult(IdentityResult.Success);
        ((FakeUserManager)_fakeUserManager).AddToRolesFunc = (_, roles) => Task.FromResult(IdentityResult.Failed(new IdentityError { Description = "Cannot add role" }));

        var dto = new ApplicationUserUpdateDto { Roles = newRoles };

        Func<Task> act = async () => await UpdateUser(id, dto);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task UpdateUser_WhenAdminRoleGranted_AlertsAdmins()
    {
        var existing = CreateApplicationUser("user1", "user1");
        var roles = new List<string> { Roles.User };
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(roles.ToList());
        fake.AddToRolesFunc = (_, added) =>
        {
            roles = added.ToList();
            return Task.FromResult(IdentityResult.Success);
        };

        await UpdateUser("user1", new ApplicationUserUpdateDto { Roles = [Roles.User, Roles.Admin] });

        await _adminAlerts.Received(1).AdminRoleGrantedAsync("user1", "user1", Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task UpdateUser_WhenAlreadyAdmin_DoesNotAlert()
    {
        var existing = CreateApplicationUser("user1", "user1");
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(new List<string> { Roles.Admin });

        await UpdateUser("user1", new ApplicationUserUpdateDto { Roles = [Roles.Admin, Roles.User], Name = "Nieuw" });

        await _adminAlerts.DidNotReceiveWithAnyArgs().AdminRoleGrantedAsync(default!, default);
    }

    [TestMethod]
    public async Task UpdateUser_WhenOtherRoleGranted_DoesNotAlert()
    {
        var existing = CreateApplicationUser("user1", "user1");
        var roles = new List<string> { Roles.Guest };
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(roles.ToList());
        fake.AddToRolesFunc = (_, added) =>
        {
            roles = added.ToList();
            return Task.FromResult(IdentityResult.Success);
        };

        await UpdateUser("user1", new ApplicationUserUpdateDto { Roles = [Roles.User] });

        await _adminAlerts.DidNotReceiveWithAnyArgs().AdminRoleGrantedAsync(default!, default);
    }

    [TestMethod]
    public async Task UpdateUser_ApprovingAPendingAccount_TellsTheMember()
    {
        var existing = CreateApplicationUser("user1", "user1");
        existing.Email = "lid@example.com";
        existing.EmailConfirmed = true;
        var roles = new List<string> { Roles.Guest };
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(roles.ToList());
        fake.AddToRolesFunc = (_, added) =>
        {
            roles = added.ToList();
            return Task.FromResult(IdentityResult.Success);
        };

        await UpdateUser("user1", new ApplicationUserUpdateDto { Roles = [Roles.Guest, Roles.User] });

        await _userNotifier.Received(1).NotifyAsync("user1", UpdateUserHandler.ApprovedTitle, UpdateUserHandler.ApprovedMessage, "/pos", true, NotificationType.General);
        await _memberEmail.Received(1).SendMemberEmailAsync("lid@example.com", UpdateUserHandler.ApprovedTitle, UpdateUserHandler.ApprovedMessage, "/pos", "Naar SSSKL");
    }

    [TestMethod]
    public async Task UpdateUser_MemberAlreadyApproved_TellsNobody()
    {
        var existing = CreateApplicationUser("user1", "user1");
        var roles = new List<string> { Roles.User };
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(roles.ToList());
        fake.AddToRolesFunc = (_, added) =>
        {
            roles = added.ToList();
            return Task.FromResult(IdentityResult.Success);
        };

        await UpdateUser("user1", new ApplicationUserUpdateDto { Roles = [Roles.User, "Leiding"] });

        await _userNotifier.DidNotReceiveWithAnyArgs().NotifyAsync(default!, default!, default!, default, default, default);
        await _memberEmail.DidNotReceiveWithAnyArgs().SendMemberEmailAsync(default!, default!, default!, default, default);
    }

    [TestMethod]
    public async Task UpdateUser_ApprovalNoticeFails_StillApproves()
    {
        var existing = CreateApplicationUser("user1", "user1");
        var roles = new List<string> { Roles.Guest };
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(existing);
        fake.GetRolesFunc = _ => Task.FromResult<IList<string>>(roles.ToList());
        fake.AddToRolesFunc = (_, added) =>
        {
            roles = added.ToList();
            return Task.FromResult(IdentityResult.Success);
        };
        _userNotifier.NotifyAsync(default!, default!, default!, default, default, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("push")));

        var result = await UpdateUser("user1", new ApplicationUserUpdateDto { Roles = [Roles.User] });

        result.Should().NotBeNull();
        await _memberEmail.DidNotReceiveWithAnyArgs().SendMemberEmailAsync(default!, default!, default!, default, default);
    }

    [TestMethod]
    public async Task DeleteUser_AlertsAdminsAfterArchiving()
    {
        var user = CreateApplicationUser("user1", "user1");
        var archived = false;
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        _mockUserRepository.Archive("user1", Arg.Any<string>(), Arg.Any<DateTime>())
            .Returns(_ =>
            {
                archived = true;
                return Task.CompletedTask;
            });
        _adminAlerts.MemberDeletedAsync("user1", "user1", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                archived.Should().BeTrue("the archived member has no roles left, so it isn't among the alerted admins");
                return Task.CompletedTask;
            });

        await DeleteUser("user1");

        await _adminAlerts.Received(1).MemberDeletedAsync("user1", "user1", Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task DeleteUser_WhenArchiveFails_DoesNotAlert()
    {
        var user = CreateApplicationUser("user1");
        var fake = (FakeUserManager)_fakeUserManager;
        fake.FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        _mockUserRepository.Archive("user1", Arg.Any<string>(), Arg.Any<DateTime>())
            .Returns<Task>(_ => throw new InvalidOperationException("nope"));

        Func<Task> act = () => DeleteUser("user1");

        await act.Should().ThrowAsync<InvalidOperationException>();
        await _adminAlerts.DidNotReceiveWithAnyArgs().MemberDeletedAsync(default!, default);
    }

    #region Paged and Count Tests

    [TestMethod]
    public async Task GetUsers_Paged_ShouldReturnUsersAndCountFromRepository()
    {
        var users = new List<ApplicationUser> { CreateApplicationUser("u1") };
        _mockUserRepository.GetAllPaged(10, 5).Returns(users);
        _mockUserRepository.GetCount().Returns(42);

        var result = await GetUsers(10, 5);

        result.Items.Should().ContainSingle().Which.Id.Should().Be("u1");
        result.TotalCount.Should().Be(42);
    }

    [TestMethod]
    public async Task GetUsers_ForAdmin_ShouldReturnAllUsersAndAdminCount()
    {
        var users = new List<ApplicationUser> { CreateApplicationUser("u1") };
        _mockUserRepository.GetAllForAdminPaged(10, 5).Returns(users);
        _mockUserRepository.GetCountAll().Returns(100);

        var result = await GetUsers(10, 5, forAdmin: true);

        result.Items.Should().ContainSingle().Which.Id.Should().Be("u1");
        result.TotalCount.Should().Be(100);
        await _mockUserRepository.DidNotReceive().GetAllPaged(Arg.Any<int>(), Arg.Any<int>());
    }

    [TestMethod]
    public async Task GetUsers_ForAdmin_FlagsPendingAndArchivedAccounts()
    {
        var pending = CreateApplicationUser("pending");
        var member = CreateApplicationUser("member");
        var memberAlsoGuest = CreateApplicationUser("both");
        var archived = CreateApplicationUser("archived");
        archived.ArchivedOn = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        _mockUserRepository.GetAllForAdminPaged(0, 50).Returns(new List<ApplicationUser> { pending, member, memberAlsoGuest, archived });
        _mockRoleRepository.GetRoleNamesByUserIds(Arg.Any<IEnumerable<string>>())
            .Returns(new Dictionary<string, IReadOnlyList<string>>
            {
                ["pending"] = [Roles.Guest],
                ["member"] = [Roles.User],
                ["both"] = [Roles.Guest, Roles.User],
            });

        var result = await GetUsers(0, 50, forAdmin: true);

        result.Items.Single(u => u.Id == "pending").MembershipPending.Should().BeTrue();
        result.Items.Single(u => u.Id == "member").MembershipPending.Should().BeFalse();
        result.Items.Single(u => u.Id == "both").MembershipPending.Should().BeFalse();
        result.Items.Single(u => u.Id == "archived").ArchivedOn.Should().Be(archived.ArchivedOn);
        result.Items.Single(u => u.Id == "member").ArchivedOn.Should().BeNull();
    }

    [TestMethod]
    public async Task GetUsers_ForAdmin_ReturnsTheRolesOfEachAccount()
    {
        _mockUserRepository.GetAllForAdminPaged(0, 50).Returns(new List<ApplicationUser> { CreateApplicationUser("member"), CreateApplicationUser("none") });
        _mockRoleRepository.GetRoleNamesByUserIds(Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "member", "none" })))
            .Returns(new Dictionary<string, IReadOnlyList<string>> { ["member"] = [Roles.Admin, Roles.User] });

        var result = await GetUsers(0, 50, forAdmin: true);

        result.Items.Single(u => u.Id == "member").Roles.Should().Equal(Roles.Admin, Roles.User);
        result.Items.Single(u => u.Id == "none").Roles.Should().BeEmpty();
        result.Items.Single(u => u.Id == "none").MembershipPending.Should().BeFalse();
    }

    [TestMethod]
    public async Task GetUsers_ForMembers_LeavesTheAdminFlagsOut()
    {
        _mockUserRepository.GetAllPaged(0, 10).Returns(new List<ApplicationUser> { CreateApplicationUser("u1") });

        var result = await GetUsers(0, 10);

        result.Items.Single().MembershipPending.Should().BeNull();
        result.Items.Single().Roles.Should().BeNull();
        await _mockRoleRepository.DidNotReceive().GetRoleNamesByUserIds(Arg.Any<IEnumerable<string>>());
    }

    [TestMethod]
    public async Task GetUserRoles_ShouldReturnTheRoleNamesInOneQuery()
    {
        var id = "user1";
        _mockRoleRepository.GetRoleNamesByUserIds(Arg.Is<IEnumerable<string>>(ids => ids.Single() == id))
            .Returns(new Dictionary<string, IReadOnlyList<string>> { [id] = ["Role1", "Role2"] });

        var result = await GetUserRoles(id);

        result.Should().BeEquivalentTo(["Role1", "Role2"]);
        await _mockUserRepository.DidNotReceive().FindById(Arg.Any<string>());
    }

    [TestMethod]
    public async Task GetUserRoles_UserWithoutRoles_ReturnsEmpty()
    {
        var id = "archived";
        _mockRoleRepository.GetRoleNamesByUserIds(Arg.Any<IEnumerable<string>>())
            .Returns(new Dictionary<string, IReadOnlyList<string>>());
        _mockUserRepository.FindById(id).Returns(CreateApplicationUser(id));

        var result = await GetUserRoles(id);

        result.Should().BeEmpty();
    }

    [TestMethod]
    public async Task GetUserRoles_WhenUserMissing_ThrowsNotFound()
    {
        _mockRoleRepository.GetRoleNamesByUserIds(Arg.Any<IEnumerable<string>>())
            .Returns(new Dictionary<string, IReadOnlyList<string>>());

        var act = () => GetUserRoles("missing");
        await act.Should().ThrowAsync<NotFoundException>();
    }

    #endregion

    #region Profile Picture Tests

    [TestMethod]
    public async Task UpdateProfilePictureAsync_WithValidImage_ShouldUploadAndStore()
    {
        // Arrange
        var userId = "user1";
        var user = CreateApplicationUser(userId);

        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        
        // 1x1 transparent PNG
        var pngBytes = new byte[] { 
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 
            0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41, 0x54, 0x08, 0xD7, 0x63, 0x60, 0x00, 0x00, 0x00, 
            0x02, 0x00, 0x01, 0xE2, 0x21, 0xBC, 0x33, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 
            0x42, 0x60, 0x82 
        };
        using var stream = new MemoryStream(pngBytes);
        
        var blobItem = new BlobStorageItem { Id = Guid.NewGuid(), FileName = "test.png", Uri = "http://test.com/test.png" };
        _mockBlobAgent.UploadFileToBlobAsync(Arg.Any<string>(), "image/png", Arg.Any<Stream>()).Returns(blobItem);

        // Act
        await UpdateProfilePictureAsync(userId, stream);

        // Assert
        user.ProfileImageId.Should().Be(blobItem.Id);
        await _mockUserImageRepository.Received(1).Add(Arg.Is<UserImage>(i => i.Id == blobItem.Id && i.FileName == "test.png"));
        await _mockBlobAgent.Received(1).UploadFileToBlobAsync(Arg.Any<string>(), "image/png", Arg.Any<Stream>());
    }

    [TestMethod]
    public async Task DeleteProfilePictureAsync_WithExistingPicture_ShouldCleanup()
    {
        // Arrange
        var userId = "user1";
        var user = CreateApplicationUser(userId);
        var image = new UserImage { Id = Guid.NewGuid(), FileName = "old.png", User = user };
        user.ProfileImage = image;
        user.ProfileImageId = image.Id;
        
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        _mockUserImageRepository.GetById(image.Id).Returns(image);

        // Act
        await DeleteProfilePictureAsync(userId);

        // Assert
        user.ProfileImageId.Should().BeNull();
        await _mockUserImageRepository.Received(1).Delete(image);
        await _mockBlobAgent.Received(1).DeleteFileToBlobAsync("old.png");
    }

    [TestMethod]
    public async Task UpdateProfilePictureAsync_DropsTheGpsLocationOfThePhoto()
    {
        var userId = "user-gps";
        var user = CreateApplicationUser(userId);
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);

        byte[]? stored = null;
        _mockBlobAgent.UploadFileToBlobAsync(Arg.Any<string>(), "image/png", Arg.Any<Stream>())
            .Returns(call =>
            {
                using var copy = new MemoryStream();
                call.Arg<Stream>().CopyTo(copy);
                stored = copy.ToArray();
                return new BlobStorageItem { Id = Guid.NewGuid(), FileName = "gps.png", Uri = "http://test.com/gps.png" };
            });

        await using var photo = await PhotoWithGpsAsync();
        await UpdateProfilePictureAsync(userId, photo);

        stored.Should().NotBeNull();
        TestImages.Inspect(stored!).Width.Should().Be(ProfilePictures.Size);
        HasMetadata(stored!).Should().BeFalse();
    }

    [TestMethod]
    public async Task StripProfilePictureMetadata_ReencodesOldPicturesOnce()
    {
        var user = CreateApplicationUser("user-old-picture");
        var oldImage = new UserImage { Id = Guid.NewGuid(), FileName = "old.jpg", User = user };
        user.ProfileImageId = oldImage.Id;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        _mockUserRepository.GetIdsWithProfilePicture().Returns(new List<string> { user.Id });
        _mockUserImageRepository.GetById(oldImage.Id).Returns(oldImage);
        _mockBlobAgent.OpenDownloadStreamAsync("old.jpg").Returns(async _ => (Stream)await PhotoWithGpsAsync());

        byte[]? stored = null;
        var newItem = new BlobStorageItem { Id = Guid.NewGuid(), FileName = "new.png", Uri = "http://test.com/new.png" };
        _mockBlobAgent.UploadFileToBlobAsync(Arg.Any<string>(), "image/png", Arg.Any<Stream>())
            .Returns(call =>
            {
                using var copy = new MemoryStream();
                call.Arg<Stream>().CopyTo(copy);
                stored = copy.ToArray();
                return newItem;
            });
        var settings = Substitute.For<IGlobalSettingRepository>();
        var now = new DateTime(2026, 12, 14, 22, 0, 0, DateTimeKind.Utc);
        var sut = new StripProfilePictureMetadataHandler(_mockUserRepository, _fakeUserManager, _mockUserImageRepository,
            _mockBlobAgent, settings, NullLogger<StripProfilePictureMetadataHandler>.Instance);

        var count = await sut.Handle(new StripProfilePictureMetadataCommand(now), CancellationToken.None);

        count.Should().Be(1);
        user.ProfileImageId.Should().Be(newItem.Id, "a new id gives the picture a new URL, past any cache");
        HasMetadata(stored!).Should().BeFalse();
        await _mockBlobAgent.Received(1).DeleteFileToBlobAsync("old.jpg");
        await _mockUserImageRepository.Received(1).Delete(oldImage);
        await settings.Received(1).Upsert(GlobalSettingsKeys.ProfilePictureMetadataStrippedOn, "2026-12-14T22:00:00.0000000Z");

        // Once done, later runs do nothing.
        settings.GetByKey(GlobalSettingsKeys.ProfilePictureMetadataStrippedOn)
            .Returns(new GlobalSetting { Key = GlobalSettingsKeys.ProfilePictureMetadataStrippedOn, Value = "2026-12-14T22:00:00.0000000Z" });
        _mockUserRepository.ClearReceivedCalls();
        (await sut.Handle(new StripProfilePictureMetadataCommand(now), CancellationToken.None)).Should().Be(0);
        await _mockUserRepository.DidNotReceive().GetIdsWithProfilePicture();
    }

    [TestMethod]
    public async Task StripProfilePictureMetadata_WhenAPictureFails_IsNotMarkedDone()
    {
        var user = CreateApplicationUser("user-broken-picture");
        var image = new UserImage { Id = Guid.NewGuid(), FileName = "broken.jpg", User = user };
        user.ProfileImageId = image.Id;
        ((FakeUserManager)_fakeUserManager).FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(user);
        _mockUserRepository.GetIdsWithProfilePicture().Returns(new List<string> { user.Id });
        _mockUserImageRepository.GetById(image.Id).Returns(image);
        _mockBlobAgent.OpenDownloadStreamAsync("broken.jpg").Returns(_ => (Stream)new MemoryStream([1, 2, 3]));
        var settings = Substitute.For<IGlobalSettingRepository>();
        var sut = new StripProfilePictureMetadataHandler(_mockUserRepository, _fakeUserManager, _mockUserImageRepository,
            _mockBlobAgent, settings, NullLogger<StripProfilePictureMetadataHandler>.Instance);

        var count = await sut.Handle(new StripProfilePictureMetadataCommand(DateTime.UtcNow), CancellationToken.None);

        count.Should().Be(0);
        user.ProfileImageId.Should().Be(image.Id);
        await settings.DidNotReceive().Upsert(Arg.Any<string>(), Arg.Any<string>());
    }

    private static Task<MemoryStream> PhotoWithGpsAsync() =>
        Task.FromResult(new MemoryStream(TestImages.WithXmp(TestImages.WithExif(TestImages.Jpeg(800, 600), gps: true))));

    // Profile pictures are PNGs: no eXIf (EXIF incl. GPS), iTXt/tEXt/zTXt (XMP and text) or iCCP chunks.
    private static bool HasMetadata(byte[] png) =>
        TestImages.PngChunks(png).Any(c => c is "eXIf" or "iTXt" or "tEXt" or "zTXt" or "iCCP");

    #endregion

    // Minimal fake UserManager to allow per-test behavior via Func fields
    private class FakeUserManager : UserManager<ApplicationUser>
    {
        public Func<string, Task<ApplicationUser?>> FindByIdFunc = _ => Task.FromResult<ApplicationUser?>(null);
        public Func<ApplicationUser, string?, Task<IdentityResult>> SetUserNameFunc = (_, __) => Task.FromResult(IdentityResult.Success);
        public Func<ApplicationUser, string?, Task<IdentityResult>> SetEmailFunc = (_, __) => Task.FromResult(IdentityResult.Success);
        public Func<ApplicationUser, string?, Task<IdentityResult>> SetPhoneFunc = (_, __) => Task.FromResult(IdentityResult.Success);
        public Func<ApplicationUser, Task<IdentityResult>> UpdateFunc = _ => Task.FromResult(IdentityResult.Success);
        public Func<ApplicationUser, Task<IdentityResult>> DeleteFunc = _ => Task.FromResult(IdentityResult.Success);
        public Func<ApplicationUser, Task<IList<string>>> GetRolesFunc = _ => Task.FromResult<IList<string>>(new List<string>());
        public Func<ApplicationUser, IEnumerable<string>, Task<IdentityResult>> RemoveFromRolesFunc = (_, __) => Task.FromResult(IdentityResult.Success);
        public Func<ApplicationUser, IEnumerable<string>, Task<IdentityResult>> AddToRolesFunc = (_, __) => Task.FromResult(IdentityResult.Success);
        public Func<ApplicationUser, Task<string>> GeneratePasswordResetTokenFunc = _ => Task.FromResult(string.Empty);
        public Func<ApplicationUser, string, string, Task<IdentityResult>> ResetPasswordFunc = (_, __, ___) => Task.FromResult(IdentityResult.Success);

        public FakeUserManager(IUserStore<ApplicationUser> store, IOptions<IdentityOptions> optionsAccessor, IPasswordHasher<ApplicationUser> passwordHasher, IEnumerable<IUserValidator<ApplicationUser>> userValidators, IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators, ILookupNormalizer keyNormalizer, IdentityErrorDescriber errors, IServiceProvider services, ILogger<UserManager<ApplicationUser>> logger)
            : base(store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer, errors, services, logger)
        {
        }

        public override Task<ApplicationUser?> FindByIdAsync(string userId) => FindByIdFunc(userId);
        public override Task<IdentityResult> SetUserNameAsync(ApplicationUser user, string? userName) => SetUserNameFunc(user, userName);
        public override Task<IdentityResult> SetEmailAsync(ApplicationUser user, string? email) => SetEmailFunc(user, email);
        public override Task<IdentityResult> SetPhoneNumberAsync(ApplicationUser user, string? phoneNumber) => SetPhoneFunc(user, phoneNumber);
        public override Task<IdentityResult> UpdateAsync(ApplicationUser user) => UpdateFunc(user);
        public override Task<IdentityResult> DeleteAsync(ApplicationUser user) => DeleteFunc(user);
        public override Task<string> GeneratePasswordResetTokenAsync(ApplicationUser user) => GeneratePasswordResetTokenFunc(user);
        public override Task<IdentityResult> ResetPasswordAsync(ApplicationUser user, string token, string newPassword) => ResetPasswordFunc(user, token, newPassword);
        public override Task<IList<string>> GetRolesAsync(ApplicationUser user) => GetRolesFunc(user);
        public override Task<IdentityResult> RemoveFromRolesAsync(ApplicationUser user, IEnumerable<string> roles) => RemoveFromRolesFunc(user, roles);
        public override Task<IdentityResult> AddToRolesAsync(ApplicationUser user, IEnumerable<string> roles) => AddToRolesFunc(user, roles);
    }
}

