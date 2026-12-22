using CommunityToolkit.Mvvm.ComponentModel;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Core.Services;

/// <summary>The signed-in user (<c>GET applicationuser/me</c>), shared by POS and Profile. Singleton.</summary>
public sealed partial class CurrentUserService(ISssklApi api) : ObservableObject
{
    [ObservableProperty]
    public partial CurrentUser? User { get; private set; }

    public bool IsGuest => User?.IsInRole(RoleNames.Guest) ?? false;

    /// <summary>After every successful refresh, also when nothing changed (e.g. the home-screen widget's "bijgewerkt").</summary>
    public event EventHandler<CurrentUser>? Refreshed;

    /// <summary>A review account (Reviewer role only): the API refuses its orders and changes.</summary>
    public bool IsReadOnly => User?.ReadOnly ?? false;

    /// <summary>A self-registered account an admin hasn't approved yet: the API refuses it member data.</summary>
    public bool IsMembershipPending => User?.MembershipPending ?? false;

    /// <summary>Whether admins left the feature (an <see cref="AppFeatures"/> name) on; signed out: on.</summary>
    public bool IsFeatureEnabled(string feature) => User?.IsFeatureEnabled(feature) ?? true;

    /// <summary>The Evenementen tab shows: not for accounts waiting for approval, nor while events are switched off.</summary>
    public bool ShowsEvents => !IsMembershipPending && IsFeatureEnabled(AppFeatures.Events);

    /// <summary>The Saldo tab shows: not for accounts waiting for approval (the API refuses them their saldo).</summary>
    public bool ShowsSaldo => !IsMembershipPending;

    public async Task<CurrentUser> RefreshAsync(CancellationToken cancellationToken = default)
    {
        var user = await api.GetMeAsync(cancellationToken);
        User = user;
        Refreshed?.Invoke(this, user);
        return user;
    }

    public void Clear() => User = null;

    partial void OnUserChanged(CurrentUser? value)
    {
        OnPropertyChanged(nameof(IsGuest));
        OnPropertyChanged(nameof(IsReadOnly));
        OnPropertyChanged(nameof(IsMembershipPending));
        OnPropertyChanged(nameof(ShowsEvents));
        OnPropertyChanged(nameof(ShowsSaldo));
    }
}
