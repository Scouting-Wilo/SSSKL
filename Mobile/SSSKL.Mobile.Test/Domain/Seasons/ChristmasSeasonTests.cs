using AwesomeAssertions;
using SSSKL.Mobile.Domain.Seasons;

namespace SSSKL.Mobile.Test.Domain.Seasons;

[TestClass]
public class ChristmasSeasonTests
{
    [TestMethod]
    [DataRow(2026, 12, 5, false)]
    [DataRow(2026, 12, 6, true)]
    [DataRow(2026, 12, 25, true)]
    [DataRow(2027, 1, 1, true)]
    [DataRow(2027, 1, 6, true)]
    [DataRow(2027, 1, 7, false)]
    [DataRow(2026, 7, 15, false)]
    public void Contains_RunsFromSixDecemberToSixJanuary(int year, int month, int day, bool expected) =>
        ChristmasSeason.Contains(new DateOnly(year, month, day)).Should().Be(expected);

    [TestMethod]
    public void IsActive_FollowsTheAdminsChoice()
    {
        var summer = new DateOnly(2026, 7, 1);
        var christmas = new DateOnly(2026, 12, 24);

        ChristmasSeason.IsActive(ChristmasThemeMode.Auto, christmas).Should().BeTrue();
        ChristmasSeason.IsActive(ChristmasThemeMode.Auto, summer).Should().BeFalse();
        ChristmasSeason.IsActive(ChristmasThemeMode.On, summer).Should().BeTrue();
        ChristmasSeason.IsActive(ChristmasThemeMode.Off, christmas).Should().BeFalse();
    }

    [TestMethod]
    [DataRow("on", ChristmasThemeMode.On)]
    [DataRow(" OFF ", ChristmasThemeMode.Off)]
    [DataRow("auto", ChristmasThemeMode.Auto)]
    [DataRow("", ChristmasThemeMode.Auto)]
    [DataRow(null, ChristmasThemeMode.Auto)]
    [DataRow("kerst", ChristmasThemeMode.Auto)]
    public void ParseMode_ReadsTheSettingLikeTheSpa(string? value, ChristmasThemeMode expected) =>
        ChristmasSeason.ParseMode(value).Should().Be(expected);

    [TestMethod]
    public void ToValue_RoundTrips()
    {
        foreach (var mode in Enum.GetValues<ChristmasThemeMode>())
        {
            ChristmasSeason.ParseMode(ChristmasSeason.ToValue(mode)).Should().Be(mode);
        }
    }
}
