using SSSKL.Application.Shared;

namespace SSSKL.Application.Test.Util;

/// <summary>Feature switches for handler tests: everything on unless a test switches a feature off.</summary>
internal sealed class TestFeatureSwitches(params string[] disabled) : IFeatureSwitches
{
    public HashSet<string> Disabled { get; } = new(disabled, StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlySet<string>> GetDisabledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<string>>(Disabled);

    public Task<bool> IsEnabledAsync(string feature, CancellationToken cancellationToken = default) =>
        Task.FromResult(!Disabled.Contains(feature));
}
