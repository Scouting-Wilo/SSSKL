using AwesomeAssertions;
using SSSKL.Mobile.Presentation.Layout;

namespace SSSKL.Mobile.Test.Presentation.Layout;

[TestClass]
public class ContentWidthTests
{
    [TestMethod]
    [DataRow(390d, 0d)]   // phone
    [DataRow(640d, 0d)]   // exactly the maximum
    [DataRow(820d, 90d)]  // iPad Air portrait
    [DataRow(1181d, 270d)] // odd width: whole units
    public void SideInset_CentresTheContentOnWideScreens(double width, double expected) =>
        ContentWidth.SideInset(width).Should().Be(expected);

    [TestMethod]
    public void SideInset_NoMaximumOrNoWidthYet_LeavesTheFullWidth()
    {
        ContentWidth.SideInset(1000, maximum: 0).Should().Be(0);
        ContentWidth.SideInset(double.NaN).Should().Be(0);
        ContentWidth.SideInset(-1).Should().Be(0);
    }
}
