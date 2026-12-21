using AwesomeAssertions;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Navigation;

namespace SSSKL.Mobile.Test.Presentation.Navigation;

[TestClass]
public class QuickActionMenuTests
{
    [TestMethod]
    public void Items_AreKassaSaldoEventsAndChooser() =>
        QuickActionMenu.Items.Select(a => NativeRoutes.Resolve(a.Path)?.Page).Should().Equal(
            NativePage.Pos, NativePage.TopUps, NativePage.Events, NativePage.Chooser);

    [TestMethod]
    public void Items_FitOnEveryPlatform()
    {
        // iOS shows four quick actions.
        QuickActionMenu.Items.Should().HaveCountLessThanOrEqualTo(4);
        QuickActionMenu.Items.Select(a => a.Id).Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void Items_UseTheAppsIcons()
    {
        var icons = typeof(Icons).GetFields().Select(f => (string)f.GetValue(null)!).ToList();

        QuickActionMenu.Items.Should().OnlyContain(a => icons.Contains(a.Icon) && !string.IsNullOrWhiteSpace(a.Title));
    }

    [TestMethod]
    public void Items_AreAcceptedAsLaunchActions()
    {
        var launch = new LaunchActions();

        QuickActionMenu.Items.Should().OnlyContain(a => launch.Offer(a.Path));
    }

    [TestMethod]
    public void For_LeavesOutSwitchedOffEventsAndChooser()
    {
        var user = new SSSKL.Mobile.Domain.Models.CurrentUser
        {
            Id = "me",
            DisabledFeatures = [SSSKL.Mobile.Domain.Models.AppFeatures.Events, SSSKL.Mobile.Domain.Models.AppFeatures.Chooser],
        };

        QuickActionMenu.For(user).Select(a => a.Id).Should().Equal("pos", "saldo");
        QuickActionMenu.For(null).Should().BeSameAs(QuickActionMenu.Items);
        QuickActionMenu.For(new SSSKL.Mobile.Domain.Models.CurrentUser { Id = "me" }).Should().Equal(QuickActionMenu.Items);
    }
}
