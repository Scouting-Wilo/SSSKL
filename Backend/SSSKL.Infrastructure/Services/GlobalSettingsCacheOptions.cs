namespace SSSKL.Infrastructure.Services;

public class GlobalSettingsCacheOptions
{
    public const string SectionName = "GlobalSettings";

    /// <summary>
    /// How long loaded settings are kept. A write through the API clears the cache of the instance that handled
    /// it straight away; other instances (App Service scale-out) pick the change up after at most this long.
    /// </summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(1);
}
