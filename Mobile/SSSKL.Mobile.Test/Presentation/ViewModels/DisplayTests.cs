using AwesomeAssertions;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class DisplayTests
{
    // 10:00 UTC on 18 Dec is 11:00 in Amsterdam (winter time).
    private static readonly DateTime Now = new(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void FriendlyDay_NamesTodayYesterdayAndTomorrow()
    {
        Display.FriendlyDay(new DateTime(2026, 12, 18, 22, 59, 0), Now).Should().Be("Vandaag");
        // 23:30 UTC on the 17th is 00:30 on the 18th in Amsterdam
        Display.FriendlyDay(new DateTime(2026, 12, 17, 23, 30, 0), Now).Should().Be("Vandaag");
        Display.FriendlyDay(new DateTime(2026, 12, 17, 12, 0, 0), Now).Should().Be("Gisteren");
        Display.FriendlyDay(new DateTime(2026, 12, 19, 12, 0, 0), Now).Should().Be("Morgen");
    }

    [TestMethod]
    public void FriendlyDay_OtherDaysShowTheWeekday_AndTheYearOnlyWhenItDiffers()
    {
        Display.FriendlyDay(new DateTime(2026, 12, 12, 12, 0, 0), Now).Should().Be("za 12 dec");
        Display.FriendlyDay(new DateTime(2027, 1, 9, 12, 0, 0), Now).Should().Be("za 9 jan 2027");
    }

    [TestMethod]
    public void FriendlyDateTime_AddsTheLocalTime() =>
        Display.FriendlyDateTime(new DateTime(2026, 12, 18, 19, 15, 0), Now).Should().Be("Vandaag, 20:15");
}
