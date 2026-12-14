using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Services;
using SSSKL.Infrastructure.Test.Util;

namespace SSSKL.Infrastructure.Test.Services;

[TestClass]
public class GlobalSettingsCacheTests : RepositoryTest
{
    public TestContext TestContext { get; set; } = null!;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private CountingFactory _factory = null!;
    private GlobalSettingsCache _sut = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        InitializeDatabase();
        _factory = new CountingFactory(GetOptions());
        _sut = new GlobalSettingsCache(_factory,
            Options.Create(new GlobalSettingsCacheOptions { CacheDuration = TimeSpan.FromMinutes(1) }), _time);
    }

    [TestCleanup]
    public void TestCleanup()
    {
        _sut.Dispose();
        CleanupDatabase();
    }

    // Writes past the cache, like another App Service instance would
    private async Task SetInDatabase(string key, string value)
    {
        await using var context = new ApplicationDbContext(GetOptions());
        var existing = await context.GlobalSetting.SingleOrDefaultAsync(s => s.Key == key, TestContext.CancellationToken);
        if (existing is null) context.GlobalSetting.Add(new GlobalSetting { Key = key, Value = value });
        else existing.Value = value;
        await context.SaveChangesAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task Reads_LoadTheTableOnce()
    {
        await SetInDatabase("A", "1");
        await SetInDatabase("B", "2");

        (await _sut.GetAsync("A", TestContext.CancellationToken))!.Value.Should().Be("1");
        (await _sut.GetAsync("B", TestContext.CancellationToken))!.Value.Should().Be("2");
        (await _sut.GetAsync("Missing", TestContext.CancellationToken)).Should().BeNull();
        (await _sut.GetValuesAsync(["A", "Missing"], TestContext.CancellationToken)).Should()
            .BeEquivalentTo(new Dictionary<string, string> { ["A"] = "1" });

        _factory.Loads.Should().Be(1);
    }

    [TestMethod]
    public async Task ConcurrentReads_ShareOneLoad()
    {
        await SetInDatabase("A", "1");

        var reads = Enumerable.Range(0, 20).Select(_ => _sut.GetAsync("A", TestContext.CancellationToken));
        var results = await Task.WhenAll(reads);

        results.Should().AllSatisfy(r => r!.Value.Should().Be("1"));
        _factory.Loads.Should().Be(1);
    }

    [TestMethod]
    public async Task Keys_AreCaseInsensitive()
    {
        await SetInDatabase("MinimumSaldo", "-5");

        (await _sut.GetAsync("minimumsaldo", TestContext.CancellationToken))!.Key.Should().Be("MinimumSaldo");
        (await _sut.GetValuesAsync(["MINIMUMSALDO"], TestContext.CancellationToken))["minimumSaldo"].Should().Be("-5");
    }

    [TestMethod]
    public async Task GetAsync_ReturnsACopy()
    {
        await SetInDatabase("A", "1");

        var first = await _sut.GetAsync("A", TestContext.CancellationToken);
        first!.Value = "changed";

        (await _sut.GetAsync("A", TestContext.CancellationToken))!.Value.Should().Be("1");
    }

    [TestMethod]
    public async Task Invalidate_LoadsTheNewValue()
    {
        await SetInDatabase("A", "1");
        await _sut.GetAsync("A", TestContext.CancellationToken);

        await SetInDatabase("A", "2");
        (await _sut.GetAsync("A", TestContext.CancellationToken))!.Value.Should().Be("1");

        _sut.Invalidate();
        (await _sut.GetAsync("A", TestContext.CancellationToken))!.Value.Should().Be("2");
        _factory.Loads.Should().Be(2);
    }

    [TestMethod]
    public async Task Cache_ExpiresAfterTheCacheDuration()
    {
        await SetInDatabase("A", "1");
        await _sut.GetAsync("A", TestContext.CancellationToken);
        await SetInDatabase("A", "2");

        _time.Advance(TimeSpan.FromSeconds(59));
        (await _sut.GetAsync("A", TestContext.CancellationToken))!.Value.Should().Be("1");

        _time.Advance(TimeSpan.FromSeconds(1));
        (await _sut.GetAsync("A", TestContext.CancellationToken))!.Value.Should().Be("2");
        _factory.Loads.Should().Be(2);
    }

    [TestMethod]
    public async Task Invalidate_DuringALoad_KeepsTheLoadedValuesOutOfTheCache()
    {
        await SetInDatabase("A", "1");
        var gate = new TaskCompletionSource();
        _factory.BeforeLoad = gate.Task;

        var read = _sut.GetAsync("A", TestContext.CancellationToken);
        await _factory.LoadStarted.Task.WaitAsync(TestContext.CancellationToken);
        // A write lands while the load runs: the load may have read the old value, so it must not be kept
        _sut.Invalidate();
        _factory.BeforeLoad = null;
        gate.SetResult();
        await read;

        await _sut.GetAsync("A", TestContext.CancellationToken);
        _factory.Loads.Should().Be(2);
    }

    private sealed class CountingFactory(DbContextOptions<ApplicationDbContext> options) : IDbContextFactory<ApplicationDbContext>
    {
        private int _loads;
        public int Loads => _loads;
        public Task? BeforeLoad { get; set; }
        public TaskCompletionSource LoadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ApplicationDbContext CreateDbContext() => new(options);

        public async Task<ApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _loads);
            LoadStarted.TrySetResult();
            if (BeforeLoad is { } gate) await gate;
            return CreateDbContext();
        }
    }
}
