using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;
using SSSKL.Infrastructure.Persistence.Repositories;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Persistence.Repositories;

/// <summary>The minimum saldo and idempotency key in CreateRange, and correction requests.</summary>
[TestClass]
public class OrderRulesRepositoryTests : RepositoryTest
{
    public TestContext TestContext { get; set; } = null!;

    private MockDbContextFactory _factory = null!;
    private OrderRepository _orders = null!;
    private OrderCorrectionRepository _corrections = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        InitializeDatabase();
        _factory = new MockDbContextFactory(GetOptions());
        _orders = new OrderRepository(_factory);
        _corrections = new OrderCorrectionRepository(_factory);
    }

    [TestCleanup]
    public void TestCleanup() => CleanupDatabase();

    private CancellationToken CT => TestContext.CancellationToken;

    private async Task SetSaldo(decimal saldo)
    {
        await using var context = await _factory.CreateDbContextAsync();
        await context.Users.Where(u => u.Id == TestUser.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Saldo, saldo), CT);
        TestUser.Saldo = saldo;
    }

    private async Task<decimal> GetSaldo()
    {
        await using var context = await _factory.CreateDbContextAsync();
        return (await context.Users.AsNoTracking().SingleAsync(u => u.Id == TestUser.Id, CT)).Saldo;
    }

    private Order NewOrder(decimal paid, DateTime? createdOn = null) => new()
    {
        User = TestUser,
        Product = TestProduct,
        ProductNaam = TestProduct.Name,
        Amount = 1,
        Paid = paid,
        CreatedOn = createdOn ?? DateTime.UtcNow
    };

    [TestMethod]
    public async Task CreateRange_BelowMinimumSaldo_ThrowsAndSavesNothing()
    {
        await SetSaldo(1m);

        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            _orders.CreateRange([NewOrder(5m)], new OrderCreateOptions(MinimumSaldo: -2m)));

        Assert.AreEqual(1m, await GetSaldo());
        await using var context = await _factory.CreateDbContextAsync();
        Assert.AreEqual(0, await context.Order.CountAsync(CT));
    }

    [TestMethod]
    public async Task CreateRange_DownToTheMinimumSaldo_Saves()
    {
        await SetSaldo(1m);

        var created = await _orders.CreateRange([NewOrder(3m)], new OrderCreateOptions(MinimumSaldo: -2m));

        Assert.IsTrue(created);
        Assert.AreEqual(-2m, await GetSaldo());
    }

    [TestMethod]
    public async Task CreateRange_SameRequestKeyTwice_ChargesOnce()
    {
        await SetSaldo(10m);
        OrderRequestKey Key() => new() { Key = $"{TestUser.Id}:abc", RequestHash = "hash", Result = "{}" };

        var first = await _orders.CreateRange([NewOrder(2m)], new OrderCreateOptions(RequestKey: Key()));
        var second = await _orders.CreateRange([NewOrder(2m)], new OrderCreateOptions(RequestKey: Key()));

        Assert.IsTrue(first);
        Assert.IsFalse(second);
        Assert.AreEqual(8m, await GetSaldo());
        var stored = await _orders.GetRequestKey($"{TestUser.Id}:abc");
        Assert.IsNotNull(stored);
        Assert.AreEqual("hash", stored.RequestHash);
    }

    [TestMethod]
    public async Task CreateRange_RemovesExpiredRequestKeys()
    {
        await using (var context = await _factory.CreateDbContextAsync())
        {
            context.OrderRequestKey.Add(new OrderRequestKey { Key = "old", RequestHash = "h", Result = "{}", CreatedOn = DateTime.UtcNow.AddDays(-3) });
            await context.SaveChangesAsync(CT);
        }

        await _orders.CreateRange([NewOrder(1m)], new OrderCreateOptions(RequestKey: new OrderRequestKey { Key = "new", RequestHash = "h", Result = "{}" }));

        Assert.IsNull(await _orders.GetRequestKey("old"));
        Assert.IsNotNull(await _orders.GetRequestKey("new"));
    }

    private async Task<(Order Order, OrderCorrection Correction)> SeedCorrection(DateTime? createdOn = null)
    {
        var order = NewOrder(2m);
        await _orders.CreateRange([order]);
        var correction = new OrderCorrection
        {
            OrderId = order.Id,
            UserId = TestUser.Id,
            ProductName = order.ProductNaam,
            Amount = 1,
            Paid = 2m,
            OrderCreatedOn = order.CreatedOn,
            Reason = "Niet besteld",
            CreatedOn = createdOn ?? DateTime.UtcNow
        };
        await _corrections.Create(correction);
        return (order, correction);
    }

    [TestMethod]
    public async Task DeleteOrder_KeepsItsCorrectionRequestWithoutTheOrder()
    {
        var (order, correction) = await SeedCorrection();

        await _orders.Delete(order.Id);

        var stored = await _corrections.GetById(correction.Id);
        Assert.IsNull(stored.OrderId);
        Assert.AreEqual("Niet besteld", stored.Reason);
        Assert.AreEqual(TestUser.Id, stored.User.Id);
    }

    [TestMethod]
    public async Task Resolve_OnlyTheFirstCallChangesAPendingRequest()
    {
        var (_, correction) = await SeedCorrection();
        var now = DateTime.UtcNow;

        Assert.IsTrue(await _corrections.Resolve(correction.Id, OrderCorrectionStatus.Rejected, TestUser.Id, "Nee", now));
        Assert.IsFalse(await _corrections.Resolve(correction.Id, OrderCorrectionStatus.Approved, TestUser.Id, null, now));

        var stored = await _corrections.GetById(correction.Id);
        Assert.AreEqual(OrderCorrectionStatus.Rejected, stored.Status);
        Assert.AreEqual("Nee", stored.AdminNote);
        Assert.AreEqual(TestUser.Id, stored.HandledBy!.Id);
    }

    [TestMethod]
    public async Task GetLatestStatusByOrderIds_ReturnsTheNewestRequestPerOrder()
    {
        var (order, older) = await SeedCorrection(DateTime.UtcNow.AddHours(-2));
        await _corrections.Resolve(older.Id, OrderCorrectionStatus.Rejected, TestUser.Id, null, DateTime.UtcNow);
        await _corrections.Create(new OrderCorrection
        {
            OrderId = order.Id, UserId = TestUser.Id, ProductName = "Test", Amount = 1, Paid = 2m, Reason = "Nog een keer"
        });

        var latest = await _corrections.GetLatestStatusByOrderIds([order.Id, Guid.NewGuid()]);

        Assert.HasCount(1, latest);
        Assert.AreEqual(OrderCorrectionStatus.Pending, latest[order.Id]);
    }

    [TestMethod]
    public async Task GetPaged_FiltersByStatusNewestFirst()
    {
        var (_, first) = await SeedCorrection(DateTime.UtcNow.AddHours(-1));
        var (_, second) = await SeedCorrection(DateTime.UtcNow);
        var (_, handled) = await SeedCorrection(DateTime.UtcNow.AddHours(-3));
        await _corrections.Resolve(handled.Id, OrderCorrectionStatus.Approved, TestUser.Id, null, DateTime.UtcNow);

        var pending = await _corrections.GetPaged(OrderCorrectionStatus.Pending, 0, 10);

        CollectionAssert.AreEqual(new[] { second.Id, first.Id }, pending.Select(c => c.Id).ToArray());
        Assert.AreEqual(2, await _corrections.GetCount(OrderCorrectionStatus.Pending));
        Assert.AreEqual(3, await _corrections.GetCount(null));
    }

    [TestMethod]
    public async Task GetById_Unknown_ThrowsNotFound()
    {
        await Assert.ThrowsExactlyAsync<NotFoundException>(() => _corrections.GetById(Guid.NewGuid()));
    }
}
