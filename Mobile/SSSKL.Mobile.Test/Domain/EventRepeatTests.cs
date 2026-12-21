using AwesomeAssertions;
using SSSKL.Mobile.Domain.Events;

namespace SSSKL.Mobile.Test.Domain;

[TestClass]
public class EventRepeatTests
{
    private static readonly DateTime Start = new(2027, 1, 5, 20, 0, 0);

    [TestMethod]
    public void None_GivesOnlyTheFirst() =>
        EventRepeat.Starts(Start, EventRepeat.None, new DateOnly(2027, 6, 1)).Should().Equal(Start);

    [TestMethod]
    public void Weekly_UpToAndIncludingTheLastDay() =>
        EventRepeat.Starts(Start, EventRepeat.Weekly, new DateOnly(2027, 1, 26))
            .Should().Equal(Start, Start.AddDays(7), Start.AddDays(14), Start.AddDays(21));

    [TestMethod]
    public void Biweekly_SkipsAWeek() =>
        EventRepeat.Starts(Start, EventRepeat.Biweekly, new DateOnly(2027, 2, 1)).Should().Equal(Start, Start.AddDays(14));

    [TestMethod]
    public void Monthly_TakesTheLastDayOfAShorterMonth() =>
        EventRepeat.Starts(new DateTime(2027, 1, 31, 19, 0, 0), EventRepeat.Monthly, new DateOnly(2027, 3, 31))
            .Select(DateOnly.FromDateTime).Should().Equal(new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31));

    [TestMethod]
    public void StopsAYearOn() =>
        EventRepeat.Starts(Start, EventRepeat.Weekly, new DateOnly(2030, 1, 1)).Should().HaveCount(53);
}
