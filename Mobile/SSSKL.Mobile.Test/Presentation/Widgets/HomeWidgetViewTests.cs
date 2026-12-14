using AwesomeAssertions;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Widgets;

namespace SSSKL.Mobile.Test.Presentation.Widgets;

[TestClass]
public class HomeWidgetViewTests
{
    // Amsterdam time in the tests (AssemblySetup): 13:03 UTC is 14:03 in November.
    private static readonly DateTime Updated = new(2026, 11, 11, 13, 3, 0, DateTimeKind.Utc);

    private static readonly HomeWidgetEvent Kamp = new(
        Guid.Parse("3f2504e0-4f89-11d3-9a0c-0305e82c3301"), "Kamp",
        new DateTime(2026, 11, 14, 19, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 14, 23, 0, 0, DateTimeKind.Utc));

    [TestMethod]
    public void SignedOut_HasNoContent() =>
        HomeWidgetView.For(null, Updated).Should().BeNull();

    [TestMethod]
    public void SaldoAndEvent_AreFormattedLikeTheApp()
    {
        var content = HomeWidgetView.For(new HomeWidgetSnapshot(12.5m, Updated, Kamp), Updated.AddMinutes(20))!;

        content.Saldo.Should().Be("€ 12,50");
        content.EventTitle.Should().Be("Kamp");
        content.EventDate.Should().Be("za 14 nov, 20:00");
        content.EventPath.Should().Be("events/3f2504e0-4f89-11d3-9a0c-0305e82c3301");
        content.HasEvent.Should().BeTrue();
        content.Updated.Should().Be("bijgewerkt 14:03");
        content.AccessibleText.Should().Be("Saldo € 12,50. Volgend evenement: Kamp, za 14 nov, 20:00. bijgewerkt 14:03");
    }

    [TestMethod]
    public void NegativeSaldo_KeepsItsSign() =>
        HomeWidgetView.For(new HomeWidgetSnapshot(-3.5m, Updated, null), Updated)!.Saldo.Should().Be("€ -3,50");

    [TestMethod]
    public void UpdatedOnAnotherDay_ShowsTheDay() =>
        HomeWidgetView.For(new HomeWidgetSnapshot(1m, Updated, null), Updated.AddDays(1))!.Updated
            .Should().Be("bijgewerkt 11 nov, 14:03");

    [TestMethod]
    public void EndedEvent_IsLeftOut()
    {
        var content = HomeWidgetView.For(new HomeWidgetSnapshot(1m, Updated, Kamp), Kamp.EndUtc.AddMinutes(1))!;

        content.HasEvent.Should().BeFalse();
        content.EventDate.Should().BeNull();
        content.EventPath.Should().BeNull();
        content.AccessibleText.Should().Contain(Texts.WidgetNoEvent);
    }

    [TestMethod]
    public void TapTargets_AreNativePages()
    {
        NativeRoutes.Resolve(HomeWidgetView.SaldoPath)!.Page.Should().Be(NativePage.TopUps);
        NativeRoutes.Resolve(HomeWidgetView.EventsPath)!.Page.Should().Be(NativePage.Events);
        NativeRoutes.Resolve(Kamp.Path)!.Page.Should().Be(NativePage.EventDetail);
    }
}
