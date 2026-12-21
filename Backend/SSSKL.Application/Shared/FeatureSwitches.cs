using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Shared;

internal sealed class FeatureSwitches(IGlobalSettingsCache settings) : IFeatureSwitches
{
    public async Task<IReadOnlySet<string>> GetDisabledAsync(CancellationToken cancellationToken = default)
    {
        var setting = await settings.GetAsync(GlobalSettingsKeys.DisabledFeatures, cancellationToken);
        return AppFeatures.Parse(setting?.Value);
    }

    public async Task<bool> IsEnabledAsync(string feature, CancellationToken cancellationToken = default) =>
        !(await GetDisabledAsync(cancellationToken)).Contains(feature);
}
