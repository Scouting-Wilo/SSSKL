using AwesomeAssertions;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Navigation;

namespace SSSKL.Mobile.Test.Presentation.Navigation;

[TestClass]
public class MoreMenuTests
{
    private static CurrentUser User(params string[] roles) => new() { Id = "u1", UserName = "jan", Roles = roles };

    private static IEnumerable<string> Paths(IEnumerable<MenuSection> sections) =>
        sections.SelectMany(s => s.Entries).Select(e => e.Path);

    [TestMethod]
    public void Build_User_ListsEveryGeneralFeatureWithoutAdmin()
    {
        // Act
        var sections = MoreMenu.Build(User(RoleNames.User), canAccessQuotes: true);

        // Assert
        sections.Select(s => s.Title).Should().Equal(Texts.SectionGeneral, Texts.SectionApp);
        Paths(sections).Should().Equal(
            "orders/personal", "orders/transfer", "quotes", "product-wishes", "lootjes", "achievements",
            "leaderboard", "stats", "users", "chooser", "discover", "settings", "about");
    }

    [TestMethod]
    [DataRow(RoleNames.User, true)]
    [DataRow(RoleNames.Admin, true)]
    [DataRow(RoleNames.Kiosk, false)]
    [DataRow(RoleNames.Reviewer, false)]
    public void Build_WithJaaroverzichtYear_ListsItFirstForMembers(string role, bool listed)
    {
        // Act
        var general = MoreMenu.Build(User(role), canAccessQuotes: true, yearInReviewYear: 2026)
            .Single(s => s.Title == Texts.SectionGeneral);

        // Assert
        (general.Entries[0].Path == MoreMenu.YearInReviewPath).Should().Be(listed);
        if (listed) general.Entries[0].Title.Should().Be("Jaaroverzicht 2026");
    }

    [TestMethod]
    public void Build_NoQuotesAccess_HidesQuotes() =>
        Paths(MoreMenu.Build(User(RoleNames.User), canAccessQuotes: false))
            .Should().NotContain("quotes");

    [TestMethod]
    public void Build_Kiosk_OnlyGetsAdminOrders()
    {
        // Act
        var sections = MoreMenu.Build(User(RoleNames.Kiosk), canAccessQuotes: true);

        // Assert
        sections.Single(s => s.Title == Texts.SectionAdmin).Entries.Select(e => e.Path).Should().Equal("admin/orders");
        Paths(sections).Should().NotContain(NativeRoutes.SaldoTransferPath);
    }

    [TestMethod]
    public void Build_ListsProductWishes_ForMembersNotKiosks()
    {
        Paths(MoreMenu.Build(User(RoleNames.User), canAccessQuotes: true)).Should().Contain(NativeRoutes.ProductWishesPath);
        Paths(MoreMenu.Build(User(RoleNames.Kiosk), canAccessQuotes: true)).Should().NotContain(NativeRoutes.ProductWishesPath);
    }

    [TestMethod]
    public void Build_ListsGiftDraws_ForMembersNotKiosks()
    {
        Paths(MoreMenu.Build(User(RoleNames.User), canAccessQuotes: true)).Should().Contain(MoreMenu.GiftDrawsPath);
        Paths(MoreMenu.Build(User(RoleNames.Reviewer), canAccessQuotes: true)).Should().Contain(MoreMenu.GiftDrawsPath);
        Paths(MoreMenu.Build(User(RoleNames.Kiosk), canAccessQuotes: true)).Should().NotContain(MoreMenu.GiftDrawsPath);
    }

    [TestMethod]
    public void Build_Reviewer_ListsSaldoTransfer() =>
        Paths(MoreMenu.Build(User(RoleNames.Reviewer), canAccessQuotes: true)).Should().Contain(NativeRoutes.SaldoTransferPath);

    [TestMethod]
    public void Build_Admin_GetsEveryAdminPage()
    {
        // Act
        var sections = MoreMenu.Build(User(RoleNames.Admin), canAccessQuotes: true);

        // Assert
        sections.Single(s => s.Title == Texts.SectionAdmin).Entries.Select(e => e.Path).Should().Equal(
            "admin/todo", "admin/orders", "admin/treasury", "admin/products", "admin/topups", "admin/users", "admin/roles",
            "admin/achievements", "admin/announcements", "admin/live-display-memes", "admin/notifications", "admin/global-settings",
            "admin/audit");
    }

    [TestMethod]
    public void Build_MarksTheFirstEntryOfEachSection()
    {
        // Act
        var sections = MoreMenu.Build(User(RoleNames.Admin), canAccessQuotes: true);

        // Assert
        foreach (var section in sections)
        {
            section.Entries.Select(e => e.IsFirst).Should().Equal(section.Entries.Select((_, i) => i == 0));
        }
    }

    [TestMethod]
    [DataRow(0, null)]
    [DataRow(-1, null)]
    [DataRow(1, "1")]
    [DataRow(9, "9")]
    [DataRow(10, "9+")]
    public void BadgeText_LikeTheSpaHeader(int count, string? expected) =>
        MoreMenu.BadgeText(count).Should().Be(expected);

    [TestMethod]
    public void SearchOnly_FindsTheTabsTheMenuLeavesOut()
    {
        Paths([MoreMenu.SearchOnly(User(RoleNames.User))]).Should().Equal("orders/saldo", "events", "profile", "notifications");
        Paths([MoreMenu.SearchOnly(User(RoleNames.Guest) with { MembershipPending = true })]).Should().Equal("profile", "notifications");
    }

    [TestMethod]
    public void Build_LeavesOutSwitchedOffFeatures()
    {
        var user = User(RoleNames.Admin) with
        {
            DisabledFeatures = [AppFeatures.Quotes, AppFeatures.SaldoTransfers, AppFeatures.Achievements, AppFeatures.Chooser, AppFeatures.YearInReview, AppFeatures.ProductWishes, AppFeatures.GiftDraws],
        };

        var paths = Paths(MoreMenu.Build(user, canAccessQuotes: true, yearInReviewYear: 2026)).ToList();

        paths.Should().NotContain(["quotes", "orders/transfer", "achievements", "admin/achievements", "chooser", MoreMenu.YearInReviewPath, "product-wishes", MoreMenu.GiftDrawsPath]);
        paths.Should().Contain(["leaderboard", "admin/roles", "admin/announcements"]);
    }

    [TestMethod]
    public void Build_PendingWithoutChooser_IsEmpty() =>
        MoreMenu.Build(User(RoleNames.Guest) with { MembershipPending = true, DisabledFeatures = [AppFeatures.Chooser] }, canAccessQuotes: false)
            .Should().BeEmpty();

    [TestMethod]
    public void SearchOnly_EventsSwitchedOff_LeavesOutEvents() =>
        Paths([MoreMenu.SearchOnly(User(RoleNames.User) with { DisabledFeatures = [AppFeatures.Events] })])
            .Should().Equal("orders/saldo", "profile", "notifications");
}
