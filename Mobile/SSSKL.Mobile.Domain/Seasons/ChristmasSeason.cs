namespace SSSKL.Mobile.Domain.Seasons;

/// <summary>The admins' choice for the Christmas look (global setting <c>ChristmasTheme</c>), like the SPA's festive.service.ts.</summary>
public enum ChristmasThemeMode
{
    /// <summary>From 6 December (after Sinterklaas) up to and including 6 January (Driekoningen). The default.</summary>
    Auto,
    On,
    Off
}

public static class ChristmasSeason
{
    /// <summary>True from 6 December up to and including 6 January.</summary>
    public static bool Contains(DateOnly date) =>
        (date.Month == 12 && date.Day >= 6) || (date.Month == 1 && date.Day <= 6);

    public static bool IsActive(ChristmasThemeMode mode, DateOnly today) =>
        mode == ChristmasThemeMode.On || (mode == ChristmasThemeMode.Auto && Contains(today));

    /// <summary>The setting's value: "on" or "off" in any casing, anything else (or nothing) is <see cref="ChristmasThemeMode.Auto"/>.</summary>
    public static ChristmasThemeMode ParseMode(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "on" => ChristmasThemeMode.On,
        "off" => ChristmasThemeMode.Off,
        _ => ChristmasThemeMode.Auto
    };

    public static string ToValue(ChristmasThemeMode mode) => mode switch
    {
        ChristmasThemeMode.On => "on",
        ChristmasThemeMode.Off => "off",
        _ => "auto"
    };
}
