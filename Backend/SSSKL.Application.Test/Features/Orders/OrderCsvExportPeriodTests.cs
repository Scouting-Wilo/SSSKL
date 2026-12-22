using AwesomeAssertions;
using SSSKL.Application.Features.Orders.Export;

namespace SSSKL.Application.Test.Features.Orders;

[TestClass]
public class OrderCsvExportPeriodTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void All_HasNoBoundsAndTheOldFileName()
    {
        OrderCsvExportPeriod.All.FromUtc.Should().BeNull();
        OrderCsvExportPeriod.All.ToUtc.Should().BeNull();
        OrderCsvExportPeriod.All.FileName(Now).Should().Be("Orders_Export_2026-12-22.csv");
    }

    [TestMethod]
    public void SingleDay_CoversThatClubDayOnly()
    {
        var period = new OrderCsvExportPeriod(new DateOnly(2026, 7, 4), new DateOnly(2026, 7, 4));

        period.FromUtc.Should().Be(new DateTime(2026, 7, 3, 22, 0, 0, DateTimeKind.Utc));
        period.ToUtc.Should().Be(new DateTime(2026, 7, 4, 22, 0, 0, DateTimeKind.Utc));
        period.FileName(Now).Should().Be("Orders_Export_2026-07-04_2026-07-04.csv");
    }

    [TestMethod]
    public void OpenSides_AreNamedBeginAndEind()
    {
        new OrderCsvExportPeriod(null, new DateOnly(2026, 3, 31)).FileName(Now).Should().Be("Orders_Export_begin_2026-03-31.csv");
        new OrderCsvExportPeriod(new DateOnly(2026, 3, 1), null).FileName(Now).Should().Be("Orders_Export_2026-03-01_eind.csv");
        new OrderCsvExportPeriod(new DateOnly(2026, 3, 1), null).ToUtc.Should().BeNull();
    }
}
