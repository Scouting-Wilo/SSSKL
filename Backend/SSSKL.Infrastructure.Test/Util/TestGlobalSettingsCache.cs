using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SSSKL.Infrastructure.Persistence;
using SSSKL.Infrastructure.Services;

namespace SSSKL.Infrastructure.Test.Util;

public static class TestGlobalSettingsCache
{
    /// <summary>A settings cache over the test database, with the default expiry.</summary>
    public static GlobalSettingsCache Create(DbContextOptions<ApplicationDbContext> options, TimeProvider? timeProvider = null) =>
        new(new MockDbContextFactory(options), Options.Create(new GlobalSettingsCacheOptions()), timeProvider ?? TimeProvider.System);
}
