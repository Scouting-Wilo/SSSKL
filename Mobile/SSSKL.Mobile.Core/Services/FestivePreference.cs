using System.Text.Json;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Domain.Seasons;

namespace SSSKL.Mobile.Core.Services;

/// <summary>
/// The Christmas look in the app: the admins' setting (<c>ChristmasTheme</c>, remembered so the welcome page knows it
/// offline), the date, and the member's own choice on this phone. The SPA pages in the app get the same choice through
/// <c>WebSessionScript</c>. Singleton.
/// </summary>
public sealed class FestivePreference(ISssklApi api, ISettingsStore store, TimeProvider time, ILogger<FestivePreference> logger)
{
    public const string SettingKey = "ChristmasTheme";

    /// <summary>The admins' setting as last loaded.</summary>
    public const string ModeStoreKey = "christmas_theme_mode";

    /// <summary>"off" when the member turned the look off on this phone; the SPA reads the same value.</summary>
    public const string EnabledStoreKey = "festive";

    /// <summary>Raised after the setting loaded with a different value, or the member flipped the switch.</summary>
    public event EventHandler? Changed;

    public ChristmasThemeMode Mode => ChristmasSeason.ParseMode(store.Get(ModeStoreKey));

    public bool Enabled => store.Get(EnabledStoreKey) != "off";

    /// <summary>Whether it is Christmas time, whatever the member chose: the settings page only shows the switch then.</summary>
    public bool SeasonActive => ChristmasSeason.IsActive(Mode, DateOnly.FromDateTime(time.GetLocalNow().DateTime));

    /// <summary>Show the lights and snow.</summary>
    public bool IsOn => SeasonActive && Enabled;

    /// <summary>The SPA's value for <see cref="Enabled"/> (localStorage <c>sssklv2-festive</c>): "off", or "" when on.</summary>
    public string WebValue => Enabled ? "" : "off";

    public void SetEnabled(bool enabled)
    {
        if (enabled == Enabled)
        {
            return;
        }
        if (enabled)
        {
            store.Remove(EnabledStoreKey);
        }
        else
        {
            store.Set(EnabledStoreKey, "off");
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Loads the admins' setting; best effort (the look is decoration), so a failure keeps the last value.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var setting = await api.GetGlobalSettingAsync(SettingKey, cancellationToken);
            var mode = ChristmasSeason.ParseMode(setting?.Value);
            if (mode == Mode)
            {
                return;
            }
            store.Set(ModeStoreKey, ChristmasSeason.ToValue(mode));
            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogDebug(ex, "Could not load the Christmas theme setting");
        }
    }
}
