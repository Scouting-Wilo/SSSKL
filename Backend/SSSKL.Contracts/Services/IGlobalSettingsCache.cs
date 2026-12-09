using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Services;

/// <summary>
/// All global settings, kept in memory so that reads don't hit the database. The whole table is loaded in one
/// query and kept until it expires or <see cref="Invalidate"/> is called (on every write through
/// <c>IGlobalSettingRepository.Upsert</c>). Invalidation only reaches this instance, so a change made on another
/// instance applies here once the cache expires.
/// </summary>
public interface IGlobalSettingsCache
{
    /// <summary>The setting with this key (case-insensitive), or null. Returns a copy: changing it changes nothing.</summary>
    Task<GlobalSetting?> GetAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>The values of those of <paramref name="keys"/> that are set, read from one snapshot.</summary>
    Task<IReadOnlyDictionary<string, string>> GetValuesAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default);

    /// <summary>Drops the cached settings, so the next read loads them again.</summary>
    void Invalidate();
}
