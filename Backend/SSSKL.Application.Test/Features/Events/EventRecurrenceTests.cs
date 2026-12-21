using AwesomeAssertions;
using SSSKL.Application.Features.Events;
using SSSKL.Application.Util;

namespace SSSKL.Application.Test.Features.Events;

[TestClass]
public class EventRecurrenceTests
{
    private static DateTime ClubTime(DateTime start, TimeSpan offset) =>
        TimeZoneInfo.ConvertTimeFromUtc(start + offset, DutchTime.Zone);

    [TestMethod]
    public void NoRepeat_GivesOnlyTheFirst()
    {
        EventRecurrence.Offsets(new DateTime(2027, 1, 5, 19, 0, 0, DateTimeKind.Utc), null, new DateOnly(2027, 6, 1))
            .Should().Equal(TimeSpan.Zero);
        EventRecurrence.Offsets(new DateTime(2027, 1, 5, 19, 0, 0, DateTimeKind.Utc), "none", new DateOnly(2027, 6, 1))
            .Should().Equal(TimeSpan.Zero);
    }

    [TestMethod]
    public void Weekly_KeepsTheClubTimeAcrossSummerTime()
    {
        // Friday 20 March 2026, 20:00 in the Netherlands (19:00 UTC); summer time starts on 29 March.
        var start = new DateTime(2026, 3, 20, 19, 0, 0, DateTimeKind.Utc);

        var offsets = EventRecurrence.Offsets(start, "weekly", new DateOnly(2026, 4, 3));

        offsets.Select(o => ClubTime(start, o)).Should().Equal(
            new DateTime(2026, 3, 20, 20, 0, 0), new DateTime(2026, 3, 27, 20, 0, 0), new DateTime(2026, 4, 3, 20, 0, 0));
        offsets[2].Should().Be(TimeSpan.FromDays(14) - TimeSpan.FromHours(1));
    }

    [TestMethod]
    public void Biweekly_SkipsAWeek()
    {
        var start = new DateTime(2027, 1, 5, 19, 0, 0, DateTimeKind.Utc);

        EventRecurrence.Offsets(start, "Biweekly", new DateOnly(2027, 2, 2))
            .Should().Equal(TimeSpan.Zero, TimeSpan.FromDays(14), TimeSpan.FromDays(28));
    }

    [TestMethod]
    public void Monthly_KeepsTheDayOrTakesTheMonthsLast()
    {
        var start = new DateTime(2027, 1, 31, 18, 0, 0, DateTimeKind.Utc);

        var days = EventRecurrence.Offsets(start, "monthly", new DateOnly(2027, 4, 30))
            .Select(o => DateOnly.FromDateTime(ClubTime(start, o)));

        days.Should().Equal(new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31), new DateOnly(2027, 4, 30));
    }

    [TestMethod]
    public void Repeats_StopAYearOn()
    {
        var start = new DateTime(2027, 1, 5, 19, 0, 0, DateTimeKind.Utc);

        EventRecurrence.Offsets(start, "weekly", new DateOnly(2030, 1, 1)).Should().HaveCount(53);
        EventRecurrence.Offsets(start, "monthly", new DateOnly(2030, 1, 1)).Should().HaveCount(13);
    }

    [TestMethod]
    public void UntilDay_ReadsAPlainDateAsIsAndAUtcMomentInClubTime()
    {
        EventRecurrence.UntilDay(new DateTime(2027, 3, 1)).Should().Be(new DateOnly(2027, 3, 1));
        // Midnight 1 March in the Netherlands, sent as UTC.
        EventRecurrence.UntilDay(new DateTime(2027, 2, 28, 23, 0, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2027, 3, 1));
    }

    [TestMethod]
    public void IsKnown_AcceptsTheThreeRepeatsAndNone()
    {
        EventRecurrence.IsKnown(null).Should().BeTrue();
        EventRecurrence.IsKnown("WEEKLY").Should().BeTrue();
        EventRecurrence.IsKnown("monthly").Should().BeTrue();
        EventRecurrence.IsKnown("daily").Should().BeFalse();
    }
}
