using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

/// <summary>Reads go through the in-memory <see cref="IGlobalSettingsCache"/>; a write clears it.</summary>
public class GlobalSettingRepository(ApplicationDbContext dbContext, IGlobalSettingsCache cache) : IGlobalSettingRepository
{
    public Task<GlobalSetting?> GetByKey(string key) => cache.GetAsync(key);

    public async Task Upsert(string key, string value)
    {
        // Keys are read case-insensitively, so update the row whatever its casing instead of adding a second one
        // (SQL Server's collation ignores case, SQLite's doesn't)
        var lowerKey = key.ToLowerInvariant();
        var setting = await dbContext.GlobalSetting.FirstOrDefaultAsync(s => s.Key.ToLower() == lowerKey);

        if (setting == null)
        {
            setting = new GlobalSetting
            {
                Key = key,
                Value = value,
                UpdatedOn = DateTime.UtcNow
            };
            dbContext.GlobalSetting.Add(setting);
        }
        else
        {
            setting.Value = value;
            setting.UpdatedOn = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync();
        cache.Invalidate();
    }
}
