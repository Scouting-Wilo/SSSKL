
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.Navigation;

/// <summary>An entry of the "Meer" menu.</summary>
/// <param name="Path">
/// SPA route the entry stands for. <see cref="NativeRoutes"/> decides whether it opens natively or in the WebView.
/// </param>
/// <param name="Badge">Shown as a counter; null hides it.</param>
public sealed record MenuEntry(string Title, string Icon, string Path, string? Badge = null)
{
    /// <summary>The first row of its section (draws no divider above itself).</summary>
    public bool IsFirst { get; init; }
}

public sealed record MenuSection
{
    public MenuSection(string title, IEnumerable<MenuEntry> entries)
    {
        Title = title;
        Entries = entries.Select((entry, index) => entry with { IsFirst = index == 0 }).ToList();
    }

    public string Title { get; }
    public IReadOnlyList<MenuEntry> Entries { get; }
}

/// <summary>
/// The "Meer" tab: every SPA feature without a tab of its own, grouped like the SPA's side menu
/// (Frontend layout/sidebar/sidebar.component.ts) and filtered on the same roles. Keep the two in step.
/// Saldo, Evenementen and Profiel have their own tabs (Notificaties is on the Profiel tab), and the card at the top
/// of the page also opens your profile; "Vingeren" is the only app-only entry.
/// </summary>
public static class MoreMenu
{
    /// <summary>The SPA's Jaaroverzicht (story cards and a picture to share); opens in the WebView.</summary>
    public const string YearInReviewPath = "jaaroverzicht";

    /// <summary>Lootjes trekken: the SPA's page in the WebView (no native page).</summary>
    public const string GiftDrawsPath = "lootjes";

    /// <summary>
    /// What the search bar finds besides the menu: the pages with a tab of their own (Mijn saldo, Evenementen, your
    /// profile) and Notificaties (on the Profiel tab), which the menu leaves out.
    /// </summary>
    public static MenuSection SearchOnly(CurrentUser user)
    {
        var entries = new List<MenuEntry>();
        if (!user.MembershipPending)
        {
            entries.Add(new(Texts.MySaldoPage, Icons.Wallet, "orders/saldo"));
            if (user.IsFeatureEnabled(AppFeatures.Events))
            {
                entries.Add(new(Texts.Events, Icons.Calendar, "events"));
            }
        }
        entries.Add(new(Texts.TabProfile, Icons.Users, "profile"));
        entries.Add(new(Texts.TabNotifications, Icons.Bell, "notifications"));
        return new(Texts.SectionGeneral, entries);
    }

    /// <summary>Builds the menu sections the user may see.</summary>
    /// <param name="yearInReviewYear">The Jaaroverzicht's year while members can open it; null hides the entry.</param>
    public static IReadOnlyList<MenuSection> Build(CurrentUser user, bool canAccessQuotes, int? yearInReviewYear = null)
    {
        // Waiting for approval: the API refuses member data, so only the app-only chooser is left (the SPA's
        // menu then shows just its pending page, settings and about; settings and about are on the Meer page).
        var chooser = user.IsFeatureEnabled(AppFeatures.Chooser);
        if (user.MembershipPending)
        {
            return chooser ? [new(Texts.SectionGeneral, [new(Texts.Chooser, Icons.HandFinger, NativeRoutes.ChooserPath)])] : [];
        }

        var general = new List<MenuEntry>();
        // Like the SPA's menu: first while it's live, members and admins only.
        if (yearInReviewYear is { } year && (user.IsInRole(RoleNames.User) || user.IsInRole(RoleNames.Admin))
            && user.IsFeatureEnabled(AppFeatures.YearInReview))
        {
            general.Add(new(Texts.YearInReview(year), Icons.Gift, YearInReviewPath));
        }
        general.Add(new(Texts.MyOrders, Icons.History, "orders/personal"));
        // Like the SPA: members, admins and review accounts (which only look); not kiosk accounts.
        if ((user.IsInRole(RoleNames.User) || user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Reviewer))
            && user.IsFeatureEnabled(AppFeatures.SaldoTransfers))
        {
            general.Add(new(Texts.SaldoTransferPage, Icons.Send, NativeRoutes.SaldoTransferPath));
        }
        if (canAccessQuotes && user.IsFeatureEnabled(AppFeatures.Quotes))
        {
            general.Add(new(Texts.Quotes, Icons.Message, "quotes"));
        }
        // Like the SPA: members, admins and review accounts (which only look); not kiosk accounts.
        if ((user.IsInRole(RoleNames.User) || user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Reviewer))
            && user.IsFeatureEnabled(AppFeatures.ProductWishes))
        {
            general.Add(new(Texts.ProductWishes, Icons.Bulb, NativeRoutes.ProductWishesPath));
        }
        // Lootjes trekken: the SPA's page in the WebView, for the same accounts as product wishes.
        if ((user.IsInRole(RoleNames.User) || user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.Reviewer))
            && user.IsFeatureEnabled(AppFeatures.GiftDraws))
        {
            general.Add(new(Texts.GiftDraws, Icons.Gift, GiftDrawsPath));
        }
        if (user.IsFeatureEnabled(AppFeatures.Achievements))
        {
            general.Add(new(Texts.Achievements, Icons.Rosette, "achievements"));
        }
        general.AddRange(
        [
            new(Texts.Leaderboard, Icons.ChartBar, "leaderboard"),
            new(Texts.Stats, Icons.ChartLine, "stats"),
            new(Texts.SaldoList, Icons.Users, "users"),
        ]);
        if (chooser)
        {
            // App only: the SPA has no finger chooser.
            general.Add(new(Texts.Chooser, Icons.HandFinger, NativeRoutes.ChooserPath));
        }

        var sections = new List<MenuSection> { new(Texts.SectionGeneral, general) };

        var isAdmin = user.IsInRole(RoleNames.Admin);
        var admin = new List<MenuEntry>();
        if (isAdmin)
        {
            // The website's admin overviews, shown in the WebView.
            admin.Add(new(Texts.AdminTodo, Icons.CircleCheck, "admin/todo"));
        }
        if (isAdmin || user.IsInRole(RoleNames.Kiosk))
        {
            admin.Add(new(Texts.AdminOrders, Icons.List, "admin/orders"));
        }
        if (isAdmin)
        {
            admin.AddRange(
            [
                new(Texts.AdminTreasury, Icons.ChartLine, "admin/treasury"),
                new(Texts.AdminProducts, Icons.Box, "admin/products"),
                new(Texts.AdminTopUps, Icons.Wallet, "admin/topups"),
                new(Texts.AdminUsers, Icons.Users, "admin/users"),
                new(Texts.AdminRoles, Icons.Id, "admin/roles"),
            ]);
            if (user.IsFeatureEnabled(AppFeatures.Achievements))
            {
                admin.Add(new(Texts.AdminAchievements, Icons.Rosette, "admin/achievements"));
            }
            admin.AddRange(
            [
                new(Texts.AdminAnnouncements, Icons.Speakerphone, "admin/announcements"),
                new(Texts.AdminLiveDisplayMemes, Icons.Photo, "admin/live-display-memes"),
                new(Texts.AdminSendNotification, Icons.Bell, "admin/notifications"),
                new(Texts.AdminGlobalSettings, Icons.AdjustmentsHorizontal, "admin/global-settings"),
                new(Texts.AdminAuditLog, Icons.History, "admin/audit"),
            ]);
        }
        if (admin.Count > 0)
        {
            sections.Add(new MenuSection(Texts.SectionAdmin, admin));
        }

        sections.Add(new MenuSection(Texts.SectionApp,
        [
            new MenuEntry(Texts.Discover, Icons.Sparkles, NativeRoutes.DiscoverPath),
            new MenuEntry(Texts.Settings, Icons.Settings, "settings"),
            new MenuEntry(Texts.About, Icons.InfoCircle, "about"),
        ]));
        return sections;
    }

    /// <summary>A counter badge like the SPA header's: nothing for 0, "9+" above 9.</summary>
    public static string? BadgeText(int count) => count switch
    {
        <= 0 => null,
        > 9 => "9+",
        _ => count.ToString(System.Globalization.CultureInfo.InvariantCulture)
    };
}
