using AwesomeAssertions;
using SSSKL.Mobile.Presentation.Layout;

namespace SSSKL.Mobile.Test.Presentation.Layout;

[TestClass]
public class PosLayoutTests
{
    [TestMethod]
    [DataRow(390d, 844d, PosLayoutMode.Compact)]  // phone portrait
    [DataRow(844d, 390d, PosLayoutMode.Wide)]     // phone landscape: the height is scarce
    [DataRow(640d, 600d, PosLayoutMode.Split)]    // small landscape window: too narrow for three columns
    [DataRow(744d, 1133d, PosLayoutMode.Split)]   // iPad mini portrait
    [DataRow(820d, 1180d, PosLayoutMode.Split)]   // iPad Air portrait
    [DataRow(1180d, 820d, PosLayoutMode.Wide)]    // iPad Air landscape
    [DataRow(1024d, 1366d, PosLayoutMode.Wide)]   // iPad Pro 13" portrait
    [DataRow(800d, 1280d, PosLayoutMode.Split)]   // Android tablet portrait
    public void For_PicksTheLayoutForTheScreen(double width, double height, PosLayoutMode expected) =>
        PosLayout.For(width, height).Should().Be(expected);

    [TestMethod]
    public void For_NoSizeYet_IsCompact()
    {
        PosLayout.For(double.NaN, double.NaN).Should().Be(PosLayoutMode.Compact);
        PosLayout.For(-1, -1).Should().Be(PosLayoutMode.Compact);
    }

    [TestMethod]
    [DataRow(300d, 2)]
    [DataRow(470d, 3)]
    [DataRow(800d, 4)]
    [DataRow(double.NaN, 2)]
    public void ProductColumns_FitsTilesOfAUsableWidth(double width, int expected) =>
        PosLayout.ProductColumns(width).Should().Be(expected);
}
