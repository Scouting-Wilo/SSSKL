using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// "Saldolijst" (SPA users): every member with their saldo, lowest first like the SPA, with a search box.
/// Tapping a member opens their profile.
/// </summary>
public sealed partial class SaldoListViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    AppEndpoints endpoints,
    ILogger<SaldoListViewModel> logger) : ObservableObject
{
    /// <summary>The SPA loads everyone at once too.</summary>
    public const int MaxUsers = 1000;

    private List<MemberRow> _all = [];

    /// <summary>The loaded members by id, for the top-up sheet (it needs the user name and saldo).</summary>
    private Dictionary<string, UserSummary> _users = [];

    public ObservableCollection<MemberRow> Members { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowSkeleton))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowSkeleton))]
    public partial bool HasLoaded { get; set; }

    /// <summary>The first load failed: the page shows its error state with a retry button.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSkeleton))]
    public partial bool HasLoadError { get; set; }

    /// <summary>Placeholders while the first load runs (not while refreshing loaded data).</summary>
    public bool ShowSkeleton => IsLoading && !HasLoaded && !HasLoadError;

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    public bool IsEmpty => HasLoaded && !IsLoading && Members.Count == 0;

    [RelayCommand]
    public async Task LoadAsync()
    {
        HasLoadError = false;
        IsLoading = true;
        try
        {
            var me = currentUser.User?.Id;
            var page = await api.GetUsersAsync(0, MaxUsers);
            _users = page.Items.ToDictionary(u => u.Id, StringComparer.Ordinal);
            _all = page.Items
                .OrderBy(u => u.Saldo)
                .ThenBy(u => u.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .Select(u => new MemberRow(u.Id, u.DisplayName, endpoints.ResolveApiUrl(u.ProfilePictureUrl),
                    Display.Money(u.Saldo), IsSelf: u.Id == me, IsDetailNegative: u.Saldo < 0))
                .ToList();
            var total = page.Items.Sum(u => u.Saldo);
            TotalSaldo = Display.Money(total);
            IsTotalNegative = total < 0;
            HasLoaded = true;
            ApplyFilter();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Loading the saldo list failed");
            HasLoadError = await LoadFailure.ReportAsync(dialogs, null, HasLoaded);
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    /// <summary>The sum of every listed member's saldo, shown to admins below the list (like the website).</summary>
    [ObservableProperty]
    public partial string TotalSaldo { get; set; } = "";

    [ObservableProperty]
    public partial bool IsTotalNegative { get; set; }

    /// <summary>Only admins see the total, and only once the list has loaded.</summary>
    public bool ShowsTotal => CanTopUp && HasLoaded && _all.Count > 0;

    partial void OnHasLoadedChanged(bool value) => OnPropertyChanged(nameof(ShowsTotal));

    /// <summary>Admins top members up from here (the API only lets admins).</summary>
    public bool CanTopUp => currentUser.User?.IsInRole(RoleNames.Admin) ?? false;

    /// <summary>
    /// Opens the member's profile; admins first choose between the profile and the top-up sheet.
    /// </summary>
    [RelayCommand]
    private async Task OpenAsync(MemberRow member)
    {
        if (member.UserId is null)
        {
            return;
        }
        if (CanTopUp && _users.TryGetValue(member.UserId, out var user))
        {
            var choice = await dialogs.ActionSheetAsync(member.Name, Texts.Cancel, null, Texts.TopUpAction, Texts.TopUpViewProfile);
            if (choice == Texts.TopUpAction)
            {
                if (await navigator.ShowTopUpAsync(new TopUpTarget(user.Id, user.UserName, user.DisplayName, user.Saldo)))
                {
                    await LoadAsync();
                }
                return;
            }
            if (choice != Texts.TopUpViewProfile)
            {
                return;
            }
        }
        await navigator.OpenAsync(NativeRoutes.UserProfilePath(member.UserId));
    }

    partial void OnQueryChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var query = Query.Trim();
        Members.Clear();
        foreach (var member in _all.Where(m => query.Length == 0 || m.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)))
        {
            Members.Add(member);
        }
        OnPropertyChanged(nameof(IsEmpty));
    }
}
