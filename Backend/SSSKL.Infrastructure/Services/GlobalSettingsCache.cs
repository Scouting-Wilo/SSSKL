using System.Collections.Frozen;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;

namespace SSSKL.Infrastructure.Services;

/// <summary>
/// Singleton <see cref="IGlobalSettingsCache"/>: the settings table is small and read on almost every request
/// (orders, products, quotes, login), so it is loaded whole and shared by all requests.
/// </summary>
public sealed class GlobalSettingsCache(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    IOptions<GlobalSettingsCacheOptions> options,
    TimeProvider timeProvider) : IGlobalSettingsCache, IDisposable
{
    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private volatile Snapshot? _snapshot;

    // Bumped by Invalidate, so a load that started before a write doesn't store the old values afterwards
    private long _generation;

    public async Task<GlobalSetting?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        var settings = await GetSnapshotAsync(cancellationToken);
        return settings.TryGetValue(key, out var setting)
            ? new GlobalSetting
            {
                Id = setting.Id,
                Key = setting.Key,
                Value = setting.Value,
                CreatedOn = setting.CreatedOn,
                UpdatedOn = setting.UpdatedOn
            }
            : null;
    }

    public async Task<IReadOnlyDictionary<string, string>> GetValuesAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default)
    {
        var settings = await GetSnapshotAsync(cancellationToken);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            if (settings.TryGetValue(key, out var setting)) values[key] = setting.Value;
        }
        return values;
    }

    public void Invalidate()
    {
        Interlocked.Increment(ref _generation);
        _snapshot = null;
    }

    public void Dispose() => _loadLock.Dispose();

    private async Task<FrozenDictionary<string, CachedSetting>> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        var snapshot = _snapshot;
        if (IsFresh(snapshot)) return snapshot!.Settings;

        // One load at a time: requests that arrive while the settings load wait for that load
        await _loadLock.WaitAsync(cancellationToken);
        try
        {
            snapshot = _snapshot;
            if (IsFresh(snapshot)) return snapshot!.Settings;

            var generation = Interlocked.Read(ref _generation);
            var settings = await LoadAsync(cancellationToken);
            var loaded = new Snapshot(settings, timeProvider.GetUtcNow() + options.Value.CacheDuration);
            if (Interlocked.Read(ref _generation) == generation) _snapshot = loaded;
            return settings;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    private bool IsFresh(Snapshot? snapshot) => snapshot is not null && timeProvider.GetUtcNow() < snapshot.ExpiresAt;

    private async Task<FrozenDictionary<string, CachedSetting>> LoadAsync(CancellationToken cancellationToken)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var rows = await context.GlobalSetting.AsNoTracking().ToListAsync(cancellationToken);

        // Keys compare case-insensitively, like the database's default collation did for lookups by key
        var settings = new Dictionary<string, CachedSetting>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            settings.TryAdd(row.Key, new CachedSetting(row.Id, row.Key, row.Value, row.CreatedOn, row.UpdatedOn));
        }
        return settings.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private sealed record CachedSetting(Guid Id, string Key, string Value, DateTime CreatedOn, DateTime UpdatedOn);

    private sealed record Snapshot(FrozenDictionary<string, CachedSetting> Settings, DateTimeOffset ExpiresAt);
}
