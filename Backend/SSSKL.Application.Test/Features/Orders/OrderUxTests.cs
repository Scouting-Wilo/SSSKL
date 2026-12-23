using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Application.Features.Orders;
using SSSKL.Application.Features.Orders.Commands.CreateOrder;
using SSSKL.Application.Features.Orders.Commands.UndoOrders;
using SSSKL.Application.Features.Orders.Queries.GetMonthlySpending;
using SSSKL.Application.Features.Orders.Queries.GetOrderInitialize;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Events;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using static SSSKL.Application.Test.Features.Orders.OrderTestData;

namespace SSSKL.Application.Test.Features.Orders;

/// <summary>Undo after ordering, frequently ordered products and monthly spending.</summary>
[TestClass]
public class OrderUxTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    private FakeTimeProvider _time = null!;
    private IOrderRepository _orders = null!;
    private IUserStatRepository _userStats = null!;
    private IApplicationUserRepository _users = null!;
    private IUserNotifier _notifier = null!;
    private IGlobalSettingRepository _settings = null!;

    [TestInitialize]
    public void Init()
    {
        _time = new FakeTimeProvider(new DateTimeOffset(Now));
        _orders = Substitute.For<IOrderRepository>();
        _userStats = Substitute.For<IUserStatRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _notifier = Substitute.For<IUserNotifier>();
        _settings = Substitute.For<IGlobalSettingRepository>();
    }

    private async Task Undo(IList<Guid> ids, string userId, bool isAdmin = false, bool notifyOthers = true) =>
        await new UndoOrdersHandler(_orders, _userStats, _users, _notifier, _settings, _time, Substitute.For<IAuditLog>(), NullLogger<UndoOrdersHandler>.Instance)
            .Handle(new UndoOrdersCommand(ids, userId, isAdmin, notifyOthers), CancellationToken.None);

    private static Order OrderFor(string userId, string? placedById, DateTime createdOn) => new()
    {
        Id = Guid.NewGuid(),
        User = new ApplicationUser { Id = userId },
        PlacedById = placedById,
        ProductNaam = "Bier",
        Amount = 1,
        Paid = 1m,
        CreatedOn = createdOn
    };

    #region CreateOrder

    [TestMethod]
    public async Task CreateOrder_ReturnsOrderIdsAndUndoDeadline_AndRecordsWhoPlacedIt()
    {
        var orders = Substitute.For<IOrderRepository>();
        var products = Substitute.For<IProductRepository>();
        var users = Substitute.For<IApplicationUserRepository>();
        var product = CreateProduct(Guid.NewGuid(), "Bier", 1m);
        var a = CreateUser("a");
        var b = CreateUser("b");
        products.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Product> { product });
        users.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { a, b });
        IList<Order>? created = null;
        await orders.CreateRange(Arg.Do<IEnumerable<Order>>(o => created = o.ToList()), Arg.Any<OrderCreateOptions?>());
        var sut = new CreateOrderHandler(orders, products, users, Substitute.For<IPurchaseNotifier>(), Substitute.For<IUserNotifier>(),
            Substitute.For<IDomainEventDispatcher>(), Substitute.For<IPushWarnings>(), Substitute.For<IGlobalSettingRepository>(),
            NullLogger<CreateOrderHandler>.Instance);
        var dto = new OrderSubmitDto { Products = [product.Id], Users = [Guid.NewGuid(), Guid.NewGuid()], Amount = 1 };

        var result = await sut.Handle(new CreateOrderCommand(dto, null, "kiosk-id"), CancellationToken.None);

        created.Should().NotBeNull().And.HaveCount(2).And.OnlyContain(o => o.PlacedById == "kiosk-id");
        result.OrderIds.Should().BeEquivalentTo(created!.Select(o => o.Id));
        result.UndoUntil.Should().Be(created!.Min(o => o.CreatedOn) + OrderUndo.Window);
    }

    [TestMethod]
    public async Task CreateOrder_WithProductAmounts_OrdersEachProductItsOwnAmount()
    {
        var orders = Substitute.For<IOrderRepository>();
        var products = Substitute.For<IProductRepository>();
        var users = Substitute.For<IApplicationUserRepository>();
        var beer = CreateProduct(Guid.NewGuid(), "Bier", 1.5m);
        var cola = CreateProduct(Guid.NewGuid(), "Cola", 1m);
        var a = CreateUser("a");
        products.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Product> { beer, cola });
        users.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { a });
        IList<Order>? created = null;
        await orders.CreateRange(Arg.Do<IEnumerable<Order>>(o => created = o.ToList()), Arg.Any<OrderCreateOptions?>());
        var sut = new CreateOrderHandler(orders, products, users, Substitute.For<IPurchaseNotifier>(), Substitute.For<IUserNotifier>(),
            Substitute.For<IDomainEventDispatcher>(), Substitute.For<IPushWarnings>(), Substitute.For<IGlobalSettingRepository>(),
            NullLogger<CreateOrderHandler>.Instance);
        var dto = new OrderSubmitDto
        {
            Products = [beer.Id, cola.Id], Users = [Guid.NewGuid()], Amount = 1,
            ProductAmounts = new Dictionary<Guid, int> { [beer.Id] = 3 }
        };

        await sut.Handle(new CreateOrderCommand(dto, null, "kiosk-id"), CancellationToken.None);

        created.Should().NotBeNull();
        created!.Single(o => o.Product == beer).Should().Match<Order>(o => o.Amount == 3 && o.Paid == 4.5m);
        created!.Single(o => o.Product == cola).Should().Match<Order>(o => o.Amount == 1 && o.Paid == 1m);
    }

    [TestMethod]
    public void OrderSubmitDto_AmountFor_FallsBackToAmount()
    {
        var listed = Guid.NewGuid();
        var dto = new OrderSubmitDto { Amount = 2, ProductAmounts = new Dictionary<Guid, int> { [listed] = 5 } };

        dto.AmountFor(listed).Should().Be(5);
        dto.AmountFor(Guid.NewGuid()).Should().Be(2);
        new OrderSubmitDto { Amount = 4 }.AmountFor(listed).Should().Be(4);
    }

    #endregion

    #region Undo

    [TestMethod]
    public void CanUndo_Rules()
    {
        var placedForOther = OrderFor("other", "me", Now.AddSeconds(-30));
        var tooOld = OrderFor("other", "me", Now - OrderUndo.Window - TimeSpan.FromSeconds(1));
        var own = OrderFor("me", null, Now.AddHours(-10));
        var ownOld = OrderFor("me", null, Now.AddDays(-2));
        var someoneElses = OrderFor("other", "third", Now);
        var day = TimeSpan.FromHours(24);

        OrderUndo.CanUndo(placedForOther, "me", false, Now, day).Should().BeTrue();
        OrderUndo.CanUndo(tooOld, "me", false, Now, day).Should().BeFalse();
        OrderUndo.CanUndo(own, "me", false, Now, day).Should().BeTrue();
        OrderUndo.CanUndo(ownOld, "me", false, Now, day).Should().BeFalse();
        OrderUndo.CanUndo(ownOld, "admin", true, Now, day).Should().BeTrue();
        OrderUndo.CanUndo(someoneElses, "me", false, Now, day).Should().BeFalse();
        OrderUndo.CanUndo(someoneElses, "admin", true, Now, day).Should().BeTrue();
        // With no self-delete window, your own order still has the short undo.
        OrderUndo.CanUndo(OrderFor("me", "me", Now.AddSeconds(-30)), "me", false, Now, TimeSpan.Zero).Should().BeTrue();
        OrderUndo.CanUndo(own, "me", false, Now, TimeSpan.Zero).Should().BeFalse();
    }

    [TestMethod]
    public async Task Undo_OrdersPlacedForOthers_DeletesRecalculatesAndNotifiesThem()
    {
        var mine = OrderFor("me", "me", Now.AddSeconds(-5));
        var theirs = OrderFor("other", "me", Now.AddSeconds(-5));
        _orders.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Order> { mine, theirs });
        _users.GetById("me").Returns(new ApplicationUser { Id = "me", Name = "Jan" });

        await Undo([mine.Id, theirs.Id], "me");

        await _orders.Received(1).Delete(mine.Id);
        await _orders.Received(1).Delete(theirs.Id);
        await _userStats.Received(1).RecalculateByUserId("me");
        await _userStats.Received(1).RecalculateByUserId("other");
        await _notifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "other" })),
            "Bestelling ongedaan gemaakt", Arg.Is<string>(m => m.Contains("Jan") && m.Contains("Bier")), "/orders/personal");
    }

    [TestMethod]
    public async Task Undo_FromKiosk_DoesNotNotify()
    {
        var order = OrderFor("other", "kiosk", Now);
        _orders.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Order> { order });

        await Undo([order.Id], "kiosk", notifyOthers: false);

        await _orders.Received(1).Delete(order.Id);
        await _notifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default, default!, default!);
    }

    [TestMethod]
    public async Task Undo_AfterTheWindow_IsForbiddenAndDeletesNothing()
    {
        var order = OrderFor("other", "me", Now - OrderUndo.Window - TimeSpan.FromMinutes(1));
        _orders.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Order> { order });

        await this.Invoking(t => t.Undo([order.Id], "me")).Should().ThrowAsync<UnauthorizedAccessException>();
        await _orders.DidNotReceive().Delete(Arg.Any<Guid>());
    }

    [TestMethod]
    public async Task Undo_UnknownOrder_ThrowsNotFound()
    {
        _orders.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Order>());

        await this.Invoking(t => t.Undo([Guid.NewGuid()], "me")).Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task Undo_NoIds_ThrowsArgumentException()
    {
        await this.Invoking(t => t.Undo([], "me")).Should().ThrowAsync<ArgumentException>();
    }

    [TestMethod]
    public async Task Undo_WhenNotifyingFails_StillSucceeds()
    {
        var order = OrderFor("other", "me", Now);
        _orders.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Order> { order });
        _users.GetById("me").Returns<ApplicationUser>(_ => throw new InvalidOperationException("boom"));

        await this.Invoking(t => t.Undo([order.Id], "me")).Should().NotThrowAsync();
        await _orders.Received(1).Delete(order.Id);
    }

    #endregion

    #region Frequent products

    [TestMethod]
    public async Task Initialize_FrequentProducts_AreTheUsersMostOrderedAvailableProducts()
    {
        var products = Substitute.For<IProductRepository>();
        var users = Substitute.For<IApplicationUserRepository>();
        var stats = Substitute.For<IProductUserStatRepository>();
        var p = Enumerable.Range(0, 7).Select(i => CreateProduct(Guid.NewGuid(), $"P{i}", 1m)).ToList();
        var unavailable = Guid.NewGuid();
        products.GetAllAvailable().Returns(p);
        users.GetAll().Returns(new List<ApplicationUser>());
        stats.GetByUserId("u1").Returns(new List<ProductUserStat>
        {
            new() { ProductId = p[0].Id, TotalOrders = 3 },
            new() { ProductId = p[1].Id, TotalOrders = 10 },
            new() { ProductId = p[2].Id, TotalOrders = 1 }, // too few
            new() { ProductId = unavailable, TotalOrders = 50 },
            new() { ProductId = p[3].Id, TotalOrders = 5 },
            new() { ProductId = p[4].Id, TotalOrders = 4 },
            new() { ProductId = p[5].Id, TotalOrders = 2 },
        });
        var sut = new GetOrderInitializeHandler(products, users, stats, Substitute.For<IProductCategoryRepository>(), Substitute.For<IGlobalSettingRepository>());

        var result = await sut.Handle(new GetOrderInitializeQuery("u1"), CancellationToken.None);

        result.FrequentProductIds.Should().Equal(p[1].Id, p[3].Id, p[4].Id, p[0].Id);
    }

    [TestMethod]
    public async Task Initialize_WithoutUser_HasNoFrequentProducts()
    {
        var products = Substitute.For<IProductRepository>();
        var users = Substitute.For<IApplicationUserRepository>();
        var stats = Substitute.For<IProductUserStatRepository>();
        products.GetAllAvailable().Returns(new List<Product> { new() { Name = "P", TrackStock = false } });
        users.GetAll().Returns(new List<ApplicationUser>());
        var sut = new GetOrderInitializeHandler(products, users, stats, Substitute.For<IProductCategoryRepository>(), Substitute.For<IGlobalSettingRepository>());

        var result = await sut.Handle(new GetOrderInitializeQuery(), CancellationToken.None);

        result.FrequentProductIds.Should().BeEmpty();
        result.Products.Single().TrackStock.Should().BeFalse();
        await stats.DidNotReceiveWithAnyArgs().GetByUserId(default!);
    }

    #endregion

    #region Monthly spending

    [TestMethod]
    public async Task MonthlySpending_GroupsByDutchMonth_AndFillsEmptyMonths()
    {
        _orders.GetPersonalSince("u1", Arg.Any<DateTime>()).Returns(new List<Order>
        {
            // 31 May 23:30 UTC is 1 June 01:30 in Amsterdam (summer time)
            new() { ProductNaam = "Bier", Amount = 2, Paid = 2.00m, CreatedOn = new DateTime(2026, 5, 31, 23, 30, 0, DateTimeKind.Utc) },
            new() { ProductNaam = "Cola", Amount = 1, Paid = 1.50m, CreatedOn = new DateTime(2026, 6, 10, 12, 0, 0, DateTimeKind.Utc) },
            new() { ProductNaam = "Bier", Amount = 1, Paid = 1.00m, CreatedOn = new DateTime(2026, 4, 2, 12, 0, 0, DateTimeKind.Utc) },
        });
        var sut = new GetMonthlySpendingHandler(_orders, _time);

        var result = await sut.Handle(new GetMonthlySpendingQuery("u1", 3), CancellationToken.None);

        result.Select(m => (m.Year, m.Month)).Should().Equal((2026, 4), (2026, 5), (2026, 6));
        result[0].Total.Should().Be(1.00m);
        result[1].Total.Should().Be(0m);
        result[1].Products.Should().BeEmpty();
        result[2].Total.Should().Be(3.50m);
        result[2].Amount.Should().Be(3);
        result[2].Products.Select(p => p.ProductName).Should().Equal("Bier", "Cola");
        // The query starts at 1 April 00:00 Amsterdam time (22:00 UTC the day before)
        await _orders.Received(1).GetPersonalSince("u1", new DateTime(2026, 3, 31, 22, 0, 0));
    }

    [TestMethod]
    public async Task MonthlySpending_ClampsTheNumberOfMonths()
    {
        _orders.GetPersonalSince(Arg.Any<string>(), Arg.Any<DateTime>()).Returns(new List<Order>());
        var sut = new GetMonthlySpendingHandler(_orders, _time);

        (await sut.Handle(new GetMonthlySpendingQuery("u1", 0), CancellationToken.None)).Should().HaveCount(1);
        (await sut.Handle(new GetMonthlySpendingQuery("u1", 500), CancellationToken.None)).Should().HaveCount(GetMonthlySpendingHandler.MaxMonths);
    }

    #endregion
}
