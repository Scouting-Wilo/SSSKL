using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Application.Features.Orders;
using SSSKL.Application.Features.Orders.Commands.CreateOrder;
using SSSKL.Application.Features.Orders.Commands.DeleteOrder;
using SSSKL.Application.Features.Orders.Commands.RequestOrderCorrection;
using SSSKL.Application.Features.Orders.Commands.ResolveOrderCorrection;
using SSSKL.Application.Features.Orders.Queries.GetOrderCorrections;
using SSSKL.Application.Features.Orders.Queries.GetPersonalOrders;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Events;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using static SSSKL.Application.Test.Features.Orders.OrderTestData;

namespace SSSKL.Application.Test.Features.Orders;

/// <summary>Split amounts, the credit limit, idempotent ordering, the self-delete window and correction requests.</summary>
[TestClass]
public class OrderRulesTests
{
    private static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
    private FakeTimeProvider _time = null!;
    private IOrderRepository _orders = null!;
    private IProductRepository _products = null!;
    private IApplicationUserRepository _users = null!;
    private IGlobalSettingRepository _settings = null!;
    private IOrderCorrectionRepository _corrections = null!;
    private IUserStatRepository _userStats = null!;
    private IRoleRepository _roles = null!;
    private IUserNotifier _notifier = null!;

    [TestInitialize]
    public void Init()
    {
        _time = new FakeTimeProvider(new DateTimeOffset(Now));
        _orders = Substitute.For<IOrderRepository>();
        _products = Substitute.For<IProductRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _settings = Substitute.For<IGlobalSettingRepository>();
        _corrections = Substitute.For<IOrderCorrectionRepository>();
        _userStats = Substitute.For<IUserStatRepository>();
        _roles = Substitute.For<IRoleRepository>();
        _notifier = Substitute.For<IUserNotifier>();
        _orders.CreateRange(Arg.Any<IEnumerable<Order>>(), Arg.Any<OrderCreateOptions?>()).Returns(true);
    }

    private void Setting(string key, string value) =>
        _settings.GetByKey(key).Returns(new GlobalSetting { Key = key, Value = value });

    private CreateOrderHandler CreateHandler() => new(_orders, _products, _users, Substitute.For<IPurchaseNotifier>(), _notifier,
        Substitute.For<IDomainEventDispatcher>(), Substitute.For<IPushWarnings>(), _settings, NullLogger<CreateOrderHandler>.Instance);

    private (Product Product, ApplicationUser User, OrderSubmitDto Dto) ArrangeOrder(decimal saldo, decimal price = 2m)
    {
        var product = CreateProduct(Guid.NewGuid(), "Bier", price);
        var user = CreateUser("jan");
        user.Saldo = saldo;
        _products.GetByIds(Arg.Any<IEnumerable<Guid>>()).Returns(new List<Product> { product });
        _users.GetByIds(Arg.Any<IEnumerable<string>>()).Returns(new List<ApplicationUser> { user });
        return (product, user, new OrderSubmitDto { Products = [product.Id], Users = [Guid.Parse(user.Id)], Amount = 1 });
    }

    #region Split amounts

    [TestMethod]
    [DataRow(1, 2, new[] { 1, 0 })]
    [DataRow(3, 2, new[] { 2, 1 })]
    [DataRow(4, 2, new[] { 2, 2 })]
    [DataRow(5, 3, new[] { 2, 2, 1 })]
    public void GenerateUserOrders_Split_AmountsAddUpToWhatWasOrdered(int amount, int people, int[] expected)
    {
        var users = Enumerable.Range(0, people).Select(i => CreateUser($"u{i}")).ToList();
        var product = CreateProduct(Guid.NewGuid(), "Bier", 3m);

        var orders = CreateOrderHandler.GenerateUserOrders(users, product, amount, goingDutch: true);

        orders.Select(o => o.Amount).Should().Equal(expected);
        orders.Sum(o => o.Amount).Should().Be(amount);
        orders.Should().OnlyContain(o => o.Paid == decimal.Round(3m / people, 2, MidpointRounding.ToPositiveInfinity) * amount);
    }

    [TestMethod]
    public void GenerateUserOrders_NotSplit_EveryoneGetsTheFullAmount()
    {
        var users = new List<ApplicationUser> { CreateUser("a"), CreateUser("b") };

        var orders = CreateOrderHandler.GenerateUserOrders(users, CreateProduct(Guid.NewGuid(), "Bier", 1.5m), 3, goingDutch: false);

        orders.Should().OnlyContain(o => o.Amount == 3 && o.Paid == 4.5m);
    }

    #endregion

    #region Credit limit

    [TestMethod]
    public async Task CreateOrder_BelowMinimumSaldo_IsRefusedWithoutSaving()
    {
        Setting(GlobalSettingsKeys.MinimumSaldo, "-10");
        var (_, _, dto) = ArrangeOrder(saldo: -9m);

        var act = () => CreateHandler().Handle(new CreateOrderCommand(dto, null), CancellationToken.None).AsTask();

        (await act.Should().ThrowAsync<ConflictException>()).WithMessage("*Test jan U*-10,00*");
        await _orders.DidNotReceiveWithAnyArgs().CreateRange(default!, default);
    }

    [TestMethod]
    public async Task CreateOrder_AtTheMinimum_PassesTheLimitToTheRepository()
    {
        Setting(GlobalSettingsKeys.MinimumSaldo, "-10,00");
        var (_, _, dto) = ArrangeOrder(saldo: -8m);

        await CreateHandler().Handle(new CreateOrderCommand(dto, null), CancellationToken.None);

        await _orders.Received(1).CreateRange(Arg.Any<IEnumerable<Order>>(), Arg.Is<OrderCreateOptions?>(o => o!.MinimumSaldo == -10m));
    }

    [TestMethod]
    public async Task CreateOrder_WithoutMinimumSetting_HasNoLimit()
    {
        var (_, _, dto) = ArrangeOrder(saldo: -500m);

        await CreateHandler().Handle(new CreateOrderCommand(dto, null), CancellationToken.None);

        await _orders.Received(1).CreateRange(Arg.Any<IEnumerable<Order>>(), Arg.Is<OrderCreateOptions?>(o => o!.MinimumSaldo == null));
    }

    #endregion

    #region Idempotency

    [TestMethod]
    public async Task CreateOrder_RepeatedKey_ReturnsTheFirstResultWithoutCharging()
    {
        var (_, user, dto) = ArrangeOrder(saldo: 10m);
        OrderRequestKey? stored = null;
        _orders.CreateRange(Arg.Any<IEnumerable<Order>>(), Arg.Do<OrderCreateOptions?>(o => stored = o?.RequestKey)).Returns(true);
        var sut = CreateHandler();

        var first = await sut.Handle(new CreateOrderCommand(dto, user.Id, user.Id, "key-1"), CancellationToken.None);
        stored.Should().NotBeNull();
        stored!.Key.Should().Be($"{user.Id}:key-1");
        _orders.GetRequestKey(stored.Key).Returns(stored);

        var second = await sut.Handle(new CreateOrderCommand(dto, user.Id, user.Id, "key-1"), CancellationToken.None);

        second.Should().BeEquivalentTo(first);
        await _orders.Received(1).CreateRange(Arg.Any<IEnumerable<Order>>(), Arg.Any<OrderCreateOptions?>());
    }

    [TestMethod]
    public async Task CreateOrder_KeyReusedForAnotherOrder_IsAConflict()
    {
        var (_, user, dto) = ArrangeOrder(saldo: 10m);
        _orders.GetRequestKey($"{user.Id}:key-1").Returns(new OrderRequestKey { Key = $"{user.Id}:key-1", RequestHash = "other", Result = "{}" });

        var act = () => CreateHandler().Handle(new CreateOrderCommand(dto, user.Id, user.Id, "key-1"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>();
        await _orders.DidNotReceiveWithAnyArgs().CreateRange(default!, default);
    }

    [TestMethod]
    public async Task CreateOrder_ConcurrentRetryWonTheRace_ReturnsItsResult()
    {
        var (_, user, dto) = ArrangeOrder(saldo: 10m);
        var winner = new OrderPlacedDto { OrderIds = [Guid.NewGuid()], UndoUntil = Now };
        OrderRequestKey? attempted = null;
        _orders.CreateRange(Arg.Any<IEnumerable<Order>>(), Arg.Do<OrderCreateOptions?>(o => attempted = o?.RequestKey)).Returns(false);
        _orders.GetRequestKey(Arg.Any<string>()).Returns(
            _ => null,
            _ => new OrderRequestKey { Key = attempted!.Key, RequestHash = attempted.RequestHash, Result = System.Text.Json.JsonSerializer.Serialize(winner) });

        var result = await CreateHandler().Handle(new CreateOrderCommand(dto, user.Id, user.Id, "key-1"), CancellationToken.None);

        result.OrderIds.Should().Equal(winner.OrderIds);
        await _notifier.DidNotReceiveWithAnyArgs().NotifyAsync(default!, default!, default!);
    }

    #endregion

    #region Self-delete window

    private DeleteOrderHandler DeleteHandler() => new(_orders, _userStats, _settings, _time, Substitute.For<IAuditLog>());

    [TestMethod]
    public async Task DeleteOrder_OwnOrderWithinTheWindow_Deletes()
    {
        var order = CreateOrder(Guid.NewGuid(), "jan", "Bier", 1, 2m, Now.AddHours(-23));
        _orders.GetById(order.Id).Returns(order);

        await DeleteHandler().Handle(new DeleteOrderCommand(order.Id, order.User.Id, IsAdmin: false), CancellationToken.None);

        await _orders.Received(1).Delete(order.Id);
    }

    [TestMethod]
    public async Task DeleteOrder_OwnOrderAfterTheWindow_IsForbidden()
    {
        var order = CreateOrder(Guid.NewGuid(), "jan", "Bier", 1, 2m, Now.AddHours(-25));
        _orders.GetById(order.Id).Returns(order);

        var act = () => DeleteHandler().Handle(new DeleteOrderCommand(order.Id, order.User.Id, IsAdmin: false), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<UnauthorizedAccessException>().WithMessage("*correctie*");
        await _orders.DidNotReceive().Delete(Arg.Any<Guid>());
    }

    [TestMethod]
    public async Task DeleteOrder_ConfiguredWindow_IsUsed()
    {
        Setting(GlobalSettingsKeys.OrderSelfDeleteHours, "1");
        var order = CreateOrder(Guid.NewGuid(), "jan", "Bier", 1, 2m, Now.AddHours(-2));
        _orders.GetById(order.Id).Returns(order);

        var act = () => DeleteHandler().Handle(new DeleteOrderCommand(order.Id, order.User.Id, IsAdmin: false), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task DeleteOrder_AdminAfterTheWindow_Deletes()
    {
        var order = CreateOrder(Guid.NewGuid(), "jan", "Bier", 1, 2m, Now.AddDays(-30));
        _orders.GetById(order.Id).Returns(order);

        await DeleteHandler().Handle(new DeleteOrderCommand(order.Id, "admin", IsAdmin: true), CancellationToken.None);

        await _orders.Received(1).Delete(order.Id);
    }

    [TestMethod]
    public async Task GetSelfDeleteWindow_InvalidOrNegative_FallsBackToTheDefault()
    {
        Setting(GlobalSettingsKeys.OrderSelfDeleteHours, "-3");
        (await OrderSettings.GetSelfDeleteWindow(_settings)).Should().Be(TimeSpan.FromHours(GlobalSettingsKeys.DefaultOrderSelfDeleteHours));
        Setting(GlobalSettingsKeys.OrderSelfDeleteHours, "0");
        (await OrderSettings.GetSelfDeleteWindow(_settings)).Should().Be(TimeSpan.Zero);
    }

    [TestMethod]
    public async Task GetPersonalOrders_SaysWhichOrdersCanBeDeletedAndWhichHaveACorrection()
    {
        var recent = CreateOrder(Guid.NewGuid(), "jan", "Bier", 1, 2m, Now.AddHours(-1));
        var old = CreateOrder(Guid.NewGuid(), "jan", "Cola", 1, 1m, Now.AddDays(-3));
        _orders.GetPersonal("jan", 0, 15).Returns(new List<Order> { recent, old });
        _orders.GetPersonalCount("jan").Returns(2);
        _corrections.GetLatestStatusByOrderIds(Arg.Any<IEnumerable<Guid>>())
            .Returns(new Dictionary<Guid, OrderCorrectionStatus> { [old.Id] = OrderCorrectionStatus.Pending });

        var result = await new GetPersonalOrdersHandler(_orders, _corrections, _settings, _time)
            .Handle(new GetPersonalOrdersQuery("jan", 0, 15), CancellationToken.None);

        result.Items.Should().SatisfyRespectively(
            r => { r.CanDelete.Should().BeTrue(); r.CorrectionStatus.Should().BeNull(); },
            o => { o.CanDelete.Should().BeFalse(); o.CorrectionStatus.Should().Be("Pending"); });
    }

    #endregion

    #region Corrections

    private RequestOrderCorrectionHandler RequestHandler() =>
        new(_orders, _corrections, _roles, _notifier, NullLogger<RequestOrderCorrectionHandler>.Instance);

    private ResolveOrderCorrectionHandler ResolveHandler() =>
        new(_corrections, _orders, _userStats, _notifier, _time, Substitute.For<IAuditLog>(), NullLogger<ResolveOrderCorrectionHandler>.Instance);

    [TestMethod]
    public async Task RequestCorrection_OwnOrder_SavesACopyAndNotifiesAdmins()
    {
        var order = CreateOrder(Guid.NewGuid(), "jan", "Bier", 2, 4m, Now.AddDays(-3));
        _orders.GetById(order.Id).Returns(order);
        _corrections.GetLatestStatusByOrderIds(Arg.Any<IEnumerable<Guid>>()).Returns(new Dictionary<Guid, OrderCorrectionStatus>());
        _roles.GetUserIdsInRoles(Arg.Any<IEnumerable<string>>()).Returns(new List<string> { "admin-1" });
        OrderCorrection? saved = null;
        await _corrections.Create(Arg.Do<OrderCorrection>(c => saved = c));

        var dto = await RequestHandler().Handle(new RequestOrderCorrectionCommand(order.Id, order.User.Id, "  Niet besteld  "), CancellationToken.None);

        saved.Should().NotBeNull();
        saved!.OrderId.Should().Be(order.Id);
        saved.Reason.Should().Be("Niet besteld");
        saved.Paid.Should().Be(4m);
        saved.Status.Should().Be(OrderCorrectionStatus.Pending);
        dto.Status.Should().Be("Pending");
        await _notifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.Single() == "admin-1"), "Correctieverzoek", Arg.Is<string>(m => m.Contains("Bier")),
            "/admin/orders", true, NotificationType.General);
    }

    [TestMethod]
    public async Task RequestCorrection_SomeoneElsesOrder_IsForbidden()
    {
        var order = CreateOrder(Guid.NewGuid(), "jan", "Bier", 1, 2m);
        _orders.GetById(order.Id).Returns(order);

        var act = () => RequestHandler().Handle(new RequestOrderCorrectionCommand(order.Id, "piet-id", "Niet besteld"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        await _corrections.DidNotReceiveWithAnyArgs().Create(default!);
    }

    [TestMethod]
    public async Task RequestCorrection_AlreadyPending_IsAConflict()
    {
        var order = CreateOrder(Guid.NewGuid(), "jan", "Bier", 1, 2m);
        _orders.GetById(order.Id).Returns(order);
        _corrections.GetLatestStatusByOrderIds(Arg.Any<IEnumerable<Guid>>())
            .Returns(new Dictionary<Guid, OrderCorrectionStatus> { [order.Id] = OrderCorrectionStatus.Pending });

        var act = () => RequestHandler().Handle(new RequestOrderCorrectionCommand(order.Id, order.User.Id, "Niet besteld"), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public async Task RequestCorrection_WithoutReason_IsRejected(string reason)
    {
        var act = () => RequestHandler().Handle(new RequestOrderCorrectionCommand(Guid.NewGuid(), "jan-id", reason), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ArgumentException>();
    }

    private OrderCorrection PendingCorrection() => new()
    {
        OrderId = Guid.NewGuid(),
        UserId = "jan-id",
        ProductName = "Bier",
        Amount = 1,
        Paid = 2m,
        Reason = "Niet besteld"
    };

    [TestMethod]
    public async Task ResolveCorrection_Approve_DeletesTheOrderAndNotifiesTheMember()
    {
        var correction = PendingCorrection();
        _corrections.GetById(correction.Id).Returns(correction);
        _corrections.Resolve(correction.Id, OrderCorrectionStatus.Approved, "admin", "Klopt", Now).Returns(true);

        await ResolveHandler().Handle(new ResolveOrderCorrectionCommand(correction.Id, "admin", true, " Klopt "), CancellationToken.None);

        await _orders.Received(1).Delete(correction.OrderId!.Value);
        await _userStats.Received(1).RecalculateByUserId("jan-id");
        await _notifier.Received(1).NotifyAsync("jan-id", "Correctie goedgekeurd", Arg.Is<string>(m => m.Contains("Klopt")),
            "/orders/personal", true, NotificationType.Orders);
    }

    [TestMethod]
    public async Task ResolveCorrection_Reject_KeepsTheOrder()
    {
        var correction = PendingCorrection();
        _corrections.GetById(correction.Id).Returns(correction);
        _corrections.Resolve(correction.Id, OrderCorrectionStatus.Rejected, "admin", null, Now).Returns(true);

        await ResolveHandler().Handle(new ResolveOrderCorrectionCommand(correction.Id, "admin", false, null), CancellationToken.None);

        await _orders.DidNotReceive().Delete(Arg.Any<Guid>());
        await _notifier.Received(1).NotifyAsync("jan-id", "Correctie afgewezen", Arg.Any<string>(),
            "/orders/personal", true, NotificationType.Orders);
    }

    [TestMethod]
    public async Task ResolveCorrection_AnotherAdminWasFirst_IsAConflictAndRefundsNothing()
    {
        var correction = PendingCorrection();
        _corrections.GetById(correction.Id).Returns(correction);
        _corrections.Resolve(default, default, default!, default, default).ReturnsForAnyArgs(false);

        var act = () => ResolveHandler().Handle(new ResolveOrderCorrectionCommand(correction.Id, "admin", true, null), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>();
        await _orders.DidNotReceive().Delete(Arg.Any<Guid>());
    }

    [TestMethod]
    public async Task ResolveCorrection_AlreadyHandled_IsAConflict()
    {
        var correction = PendingCorrection();
        correction.Status = OrderCorrectionStatus.Rejected;
        _corrections.GetById(correction.Id).Returns(correction);

        var act = () => ResolveHandler().Handle(new ResolveOrderCorrectionCommand(correction.Id, "admin", true, null), CancellationToken.None).AsTask();

        await act.Should().ThrowAsync<ConflictException>();
        await _corrections.DidNotReceiveWithAnyArgs().Resolve(default, default, default!, default, default);
    }

    [TestMethod]
    public async Task ResolveCorrection_OrderAlreadyDeleted_StillCompletes()
    {
        var correction = PendingCorrection();
        _corrections.GetById(correction.Id).Returns(correction);
        _corrections.Resolve(default, default, default!, default, default).ReturnsForAnyArgs(true);
        _orders.Delete(correction.OrderId!.Value).Returns(Task.FromException(new NotFoundException("gone")));

        await ResolveHandler().Handle(new ResolveOrderCorrectionCommand(correction.Id, "admin", true, null), CancellationToken.None);

        await _userStats.Received(1).RecalculateByUserId("jan-id");
    }

    [TestMethod]
    public async Task GetCorrections_ClampsPagingAndMaps()
    {
        var correction = PendingCorrection();
        correction.User = new ApplicationUser { Id = "jan-id", Name = "Jan", Surname = "Jansen" };
        _corrections.GetPaged(OrderCorrectionStatus.Pending, 0, 15).Returns(new List<OrderCorrection> { correction });
        _corrections.GetCount(OrderCorrectionStatus.Pending).Returns(1);

        var result = await new GetOrderCorrectionsHandler(_corrections)
            .Handle(new GetOrderCorrectionsQuery(OrderCorrectionStatus.Pending, -5, 1000), CancellationToken.None);

        result.TotalCount.Should().Be(1);
        result.Items.Single().UserFullName.Should().Be("Jan J");
        result.Items.Single().Status.Should().Be("Pending");
    }

    #endregion
}
