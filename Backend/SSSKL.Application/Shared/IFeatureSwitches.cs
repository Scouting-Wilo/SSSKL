namespace SSSKL.Application.Shared;

/// <summary>
/// Which of the <see cref="Domain.Constants.AppFeatures"/> admins switched off
/// (<see cref="Domain.Constants.GlobalSettingsKeys.DisabledFeatures"/>, read through the settings cache).
/// </summary>
public interface IFeatureSwitches
{
    /// <summary>The switched-off features, spelled as in <see cref="Domain.Constants.AppFeatures"/>.</summary>
    Task<IReadOnlySet<string>> GetDisabledAsync(CancellationToken cancellationToken = default);

    /// <summary>False when admins switched <paramref name="feature"/> off.</summary>
    Task<bool> IsEnabledAsync(string feature, CancellationToken cancellationToken = default);
}
