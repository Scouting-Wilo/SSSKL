using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A tile of "Ontdek SSSKL": a feature and the route that opens it.</summary>
public sealed record DiscoverFeature(string Title, string Description, string Icon, string Path);

/// <summary>
/// "Ontdek SSSKL", like the SPA's discover page: everything a member can do, each leading to its page, with the
/// onboarding checklist on top (always shown here, also when done or closed on the Profiel tab). Opening it marks
/// it as seen, so it no longer opens by itself (Core's <c>FeatureTour</c>), on the website either.
/// </summary>
public sealed partial class DiscoverViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IAppNavigator navigator,
    PushRegistration push,
    ILogger<DiscoverViewModel> logger) : ObservableObject
{
    public ObservableCollection<DiscoverFeature> Features { get; } = [];

    /// <summary>The onboarding checklist's steps, done ones included (they show a tick).</summary>
    public ObservableCollection<OnboardingStepItem> OnboardingSteps { get; } = [];

    [ObservableProperty]
    public partial string Greeting { get; set; } = Texts.DiscoverIntro;

    [ObservableProperty]
    public partial bool ShowOnboarding { get; set; }

    [ObservableProperty]
    public partial string OnboardingProgress { get; set; } = "";

    /// <summary>Members can order; guests and reviewers see no Kassa button.</summary>
    [ObservableProperty]
    public partial bool IsMember { get; set; }

    private bool _markedSeen;

    public async Task LoadAsync()
    {
        var user = currentUser.User;
        if (user is null)
        {
            try
            {
                user = await currentUser.RefreshAsync();
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                logger.LogWarning(ex, "Loading the current user for Ontdek SSSKL failed");
            }
        }
        IsMember = user?.IsInRole(RoleNames.User) == true;
        var name = user?.Name?.Trim();
        Greeting = string.IsNullOrEmpty(name) ? Texts.DiscoverIntro : Texts.DiscoverIntroNamed(name);

        var canAccessQuotes = await TryCanAccessQuotesAsync();
        Features.Clear();
        foreach (var feature in BuildFeatures(IsMember, canAccessQuotes, user))
        {
            Features.Add(feature);
        }

        await Task.WhenAll(MarkSeenAsync(user), LoadOnboardingAsync(user));
    }

    /// <summary>The tiles, in the SPA's order; members-only features are left out for guests.</summary>
    /// <param name="user">Leaves out the features admins switched off; null: all.</param>
    public static IReadOnlyList<DiscoverFeature> BuildFeatures(bool isMember, bool canAccessQuotes, CurrentUser? user = null)
    {
        var features = BuildAllFeatures(isMember, canAccessQuotes);
        return user is null ? features : features.Where(f => FeatureOf(f.Path) is not { } name || user.IsFeatureEnabled(name)).ToList();
    }

    /// <summary>The switchable feature a tile stands for (<see cref="AppFeatures"/>); null: always there.</summary>
    private static string? FeatureOf(string path) => path switch
    {
        NativeRoutes.SaldoTransferPath => AppFeatures.SaldoTransfers,
        "events" => AppFeatures.Events,
        "quotes" => AppFeatures.Quotes,
        "achievements" => AppFeatures.Achievements,
        NativeRoutes.ChooserPath => AppFeatures.Chooser,
        _ => null,
    };

    private static List<DiscoverFeature> BuildAllFeatures(bool isMember, bool canAccessQuotes)
    {
        var features = new List<DiscoverFeature>();
        if (isMember)
        {
            features.Add(new(Texts.DiscoverPos, Texts.DiscoverPosDescription, Icons.ShoppingCart, "pos"));
            features.Add(new(Texts.DiscoverSaldo, Texts.DiscoverSaldoDescription, Icons.Wallet, "orders/saldo"));
            features.Add(new(Texts.DiscoverTransfer, Texts.DiscoverTransferDescription, Icons.Send, NativeRoutes.SaldoTransferPath));
            features.Add(new(Texts.DiscoverOrders, Texts.DiscoverOrdersDescription, Icons.History, "orders/personal"));
        }
        features.Add(new(Texts.DiscoverEvents, Texts.DiscoverEventsDescription, Icons.Calendar, "events"));
        if (canAccessQuotes)
        {
            features.Add(new(Texts.DiscoverQuotes, Texts.DiscoverQuotesDescription, Icons.Message, "quotes"));
        }
        features.Add(new(Texts.DiscoverLeaderboard, Texts.DiscoverLeaderboardDescription, Icons.ChartBar, "leaderboard"));
        features.Add(new(Texts.DiscoverAchievements, Texts.DiscoverAchievementsDescription, Icons.Rosette, "achievements"));
        if (isMember)
        {
            features.Add(new(Texts.DiscoverStats, Texts.DiscoverStatsDescription, Icons.ChartLine, "stats"));
        }
        features.Add(new(Texts.DiscoverUsers, Texts.DiscoverUsersDescription, Icons.Users, "users"));
        features.Add(new(Texts.DiscoverNotifications, Texts.DiscoverNotificationsDescription, Icons.Bell, "notifications"));
        // App only, like in the Meer menu.
        features.Add(new(Texts.Chooser, Texts.DiscoverChooserDescription, Icons.HandFinger, NativeRoutes.ChooserPath));
        features.Add(new(Texts.DiscoverPasskeys, Texts.DiscoverPasskeysDescription, Icons.Key, SettingsViewModel.SecurityPath));
        return features;
    }

    [RelayCommand]
    private Task OpenFeatureAsync(DiscoverFeature feature) => navigator.OpenAsync(feature.Path);

    [RelayCommand]
    private Task StartAsync() => navigator.OpenAsync("pos");

    /// <summary>A tap on a step: does it here (push) or opens the page where it is done.</summary>
    [RelayCommand]
    private async Task OpenOnboardingStepAsync(OnboardingStepItem step)
    {
        if (step.IsDone)
        {
            return;
        }
        switch (step.Kind)
        {
            case OnboardingStepKind.Passkey:
                await navigator.OpenAsync(SettingsViewModel.SecurityPath);
                break;
            case OnboardingStepKind.Push:
                if (await push.GetPermissionAsync() == PushPermission.Blocked)
                {
                    // Only the system settings can allow notifications again.
                    push.OpenSystemSettings();
                    return;
                }
                await push.RegisterAsync();
                await LoadOnboardingAsync(currentUser.User);
                break;
            case OnboardingStepKind.Picture:
                // The picture is changed on the Profiel tab.
                await navigator.OpenAsync("profile");
                break;
            case OnboardingStepKind.Calendar:
                await navigator.OpenAsync("events");
                break;
        }
    }

    /// <summary>Refreshes the checklist when the page shows again (after a step on another page).</summary>
    public Task RefreshOnboardingAsync() => LoadOnboardingAsync(currentUser.User);

    private async Task LoadOnboardingAsync(CurrentUser? user)
    {
        if (user is null || !OnboardingChecklist.IsFor(user))
        {
            ShowOnboarding = false;
            return;
        }
        try
        {
            var state = await api.GetOnboardingAsync();
            var steps = OnboardingChecklist.Build(state, push.IsAvailable, push.IsRegistered);
            OnboardingSteps.Clear();
            foreach (var step in steps)
            {
                OnboardingSteps.Add(step);
            }
            OnboardingProgress = Texts.OnboardingProgress(steps.Count(s => s.IsDone), steps.Count);
            ShowOnboarding = true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Older APIs (404) or offline: the page works without the checklist.
            logger.LogWarning(ex, "Loading the onboarding checklist failed");
            ShowOnboarding = false;
        }
    }

    private async Task MarkSeenAsync(CurrentUser? user)
    {
        if (_markedSeen || user is not { FeatureTourPending: true })
        {
            return;
        }
        _markedSeen = true;
        try
        {
            await api.MarkFeatureTourSeenAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // It opens once more next time.
            logger.LogWarning(ex, "Marking Ontdek SSSKL as seen failed");
        }
    }

    private async Task<bool> TryCanAccessQuotesAsync()
    {
        try
        {
            return await api.CanAccessQuotesAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Probing quotes access failed");
            return true;
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
