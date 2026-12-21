using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// Another member's profile (the SPA's profile drawer): picture, name, description and their latest
/// achievements. Admins also see their orders and streak and can open their statistics, as the API only
/// gives statistics to the member themselves and admins. Your own profile is the Profiel tab.
/// </summary>
public sealed partial class UserProfileViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    AppEndpoints endpoints,
    ILogger<UserProfileViewModel> logger) : ObservableObject
{
    public const int RecentAchievementCount = 4;

    private string _userId = "";
    private UserSummary? _profile;

    public ObservableCollection<AchievementChip> RecentAchievements { get; } = [];

    [ObservableProperty]
    public partial string DisplayName { get; set; } = "";

    [ObservableProperty]
    public partial string UserName { get; set; } = "";

    [ObservableProperty]
    public partial string Initials { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPicture))]
    public partial string? PictureUrl { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDescription))]
    public partial string? DescriptionHtml { get; set; }

    [ObservableProperty]
    public partial bool IsAdmin { get; set; }

    /// <summary>Admins: the member's saldo above the top-up button.</summary>
    [ObservableProperty]
    public partial string SaldoText { get; set; } = "";

    [ObservableProperty]
    public partial string TotalOrders { get; set; } = "";

    [ObservableProperty]
    public partial string CurrentStreak { get; set; } = "";

    [ObservableProperty]
    public partial bool HasStats { get; set; }

    [ObservableProperty]
    public partial bool HasNoAchievements { get; set; }

    /// <summary>The achievements section shows: false while admins switched achievements off.</summary>
    [ObservableProperty]
    public partial bool ShowsAchievements { get; set; } = true;

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    public partial bool HasLoaded { get; set; }

    public bool HasPicture => PictureUrl is not null;
    public bool HasDescription => DescriptionHtml is not null;

    public void Initialize(string userId) => _userId = userId;

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var me = currentUser.User ?? await currentUser.RefreshAsync();
            IsAdmin = me.IsInRole(RoleNames.Admin);

            var profileTask = api.GetUserProfileAsync(_userId);
            ShowsAchievements = me.IsFeatureEnabled(AppFeatures.Achievements);
            var achievementsTask = ShowsAchievements
                ? TryAsync<IReadOnlyList<AchievementEntry>>(() => api.GetAchievementEntriesAsync(_userId), [])
                : Task.FromResult<IReadOnlyList<AchievementEntry>>([]);
            var statsTask = IsAdmin ? TryAsync<UserStats?>(async () => await api.GetStatsAsync(_userId), null) : Task.FromResult<UserStats?>(null);
            var profile = await profileTask;
            var achievements = await achievementsTask;
            var stats = await statsTask;

            _profile = profile;
            SaldoText = IsAdmin ? Display.Money(profile.Saldo) : "";
            DisplayName = profile.DisplayName;
            UserName = "@" + profile.UserName;
            Initials = UserItemViewModel.InitialsOf(profile.DisplayName);
            PictureUrl = endpoints.ResolveApiUrl(profile.ProfilePictureUrl);
            DescriptionHtml = string.IsNullOrWhiteSpace(profile.Description) ? null : profile.Description;

            RecentAchievements.Clear();
            foreach (var entry in achievements.OrderByDescending(a => a.DateAdded).Take(RecentAchievementCount))
            {
                RecentAchievements.Add(new AchievementChip(entry.AchievementId, entry.AchievementName, endpoints.ResolveApiUrl(entry.ImageUrl), entry.Tier));
            }
            HasNoAchievements = RecentAchievements.Count == 0;

            HasStats = stats is not null;
            if (stats is not null)
            {
                TotalOrders = Display.Number(stats.TotalOrders);
                CurrentStreak = Texts.Days(stats.CurrentStreak);
            }
            HasLoaded = true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Loading the profile of {UserId} failed", _userId);
            await dialogs.AlertAsync(Texts.Error, Texts.LoadFailed);
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private Task OpenAchievementAsync(AchievementChip chip) => navigator.OpenAsync($"achievements/{chip.AchievementId}");

    [RelayCommand]
    private Task OpenAchievementsAsync() => navigator.OpenAsync($"achievements?userId={Uri.EscapeDataString(_userId)}");

    /// <summary>Admins: the top-up sheet for this member; reloads the profile after a top-up.</summary>
    [RelayCommand]
    private async Task TopUpAsync()
    {
        if (!IsAdmin || _profile is not { } profile)
        {
            return;
        }
        if (await navigator.ShowTopUpAsync(new TopUpTarget(profile.Id, profile.UserName, profile.DisplayName, profile.Saldo)))
        {
            await LoadAsync();
        }
    }

    [RelayCommand]
    private Task OpenStatsAsync() => navigator.OpenAsync($"stats?userId={Uri.EscapeDataString(_userId)}");

    private async Task<T> TryAsync<T>(Func<Task<T>> call, T fallback)
    {
        try
        {
            return await call();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Loading part of the profile of {UserId} failed", _userId);
            return fallback;
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
