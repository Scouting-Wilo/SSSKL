using SSSKL.Mobile.Core.Services;

namespace SSSKL.Mobile.Services;

/// <summary>Core's <see cref="INetworkStatus"/> on MAUI's Connectivity.</summary>
public sealed class NetworkStatus : INetworkStatus
{
    public NetworkStatus()
    {
        Connectivity.Current.ConnectivityChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    // Unknown (some Android devices report it briefly) counts as online: better to try than to queue needlessly.
    public bool IsOnline => Connectivity.Current.NetworkAccess != NetworkAccess.None;

    public event EventHandler? Changed;
}
