using FluentAssertions;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Domain.Orders;
using SSSKL.Mobile.Infrastructure.Offline;

namespace SSSKL.Mobile.Test.Infrastructure.Offline;

[TestClass]
public class FileOfflineOrderStoreTests
{
    private string _directory = null!;

    [TestInitialize]
    public void Setup() => _directory = Path.Combine(Path.GetTempPath(), "ssskl-offline-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task Queue_RoundTripsPerUser()
    {
        var sut = new FileOfflineOrderStore(_directory);
        var order = new QueuedOrder
        {
            Key = "key-1",
            Order = new OrderSubmit([Guid.NewGuid()], [Guid.NewGuid(), Guid.NewGuid()], 2, true),
            Description = "2× Bier",
            People = ["Jan", "Piet"],
            Total = 3m,
            CreatedAt = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero),
            FailureMessage = "Onvoldoende saldo",
        };

        await sut.SaveQueueAsync("user-1", [order]);

        var loaded = await new FileOfflineOrderStore(_directory).LoadQueueAsync("user-1");
        loaded.Should().ContainSingle();
        loaded[0].Should().BeEquivalentTo(order);
        (await sut.LoadQueueAsync("user-2")).Should().BeEmpty();

        await sut.SaveQueueAsync("user-1", []);
        (await sut.LoadQueueAsync("user-1")).Should().BeEmpty();
        Directory.GetFiles(_directory).Should().BeEmpty("an empty queue leaves no file");
    }

    [TestMethod]
    public async Task Snapshot_RoundTripsAndClears()
    {
        var sut = new FileOfflineOrderStore(_directory);
        (await sut.LoadSnapshotAsync()).Should().BeNull();
        var snapshot = new PosSnapshot(
            new CurrentUser { Id = "user-1", FullName = "Jan", Roles = ["Kiosk"], Saldo = 4.5m },
            new OrderInitialize
            {
                Products = [new OrderProduct(Guid.NewGuid(), "Bier", 3, 1.5m)],
                Users = [new OrderUser("user-1", "Jan", null)],
                FrequentProductIds = [],
            },
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

        await sut.SaveSnapshotAsync(snapshot);
        var loaded = await sut.LoadSnapshotAsync();

        loaded!.User.Id.Should().Be("user-1");
        loaded.User.IsInRole("Kiosk").Should().BeTrue();
        loaded.Data.Products.Single().Name.Should().Be("Bier");
        loaded.SavedAt.Should().Be(snapshot.SavedAt);

        await sut.ClearSnapshotAsync();
        (await sut.LoadSnapshotAsync()).Should().BeNull();
    }

    [TestMethod]
    public async Task QueueFile_NameIsSafeForAnyUserId()
    {
        var sut = new FileOfflineOrderStore(_directory);

        await sut.SaveQueueAsync("../../etc", [new QueuedOrder { Key = "k", Order = new OrderSubmit([], [], 1, false) }]);

        Directory.GetFiles(_directory).Should().ContainSingle().Which.Should().StartWith(_directory);
        (await sut.LoadQueueAsync("../../etc")).Should().ContainSingle();
    }
}
