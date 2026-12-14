using AwesomeAssertions;
using SSSKL.Mobile.Presentation.Motion;

namespace SSSKL.Mobile.Test.Presentation.Motion;

[TestClass]
public class ListMotionTests
{
    [TestMethod]
    public void AppearDelay_FreshRow_StaggersByItsPlaceInTheBatch()
    {
        ListMotion.AppearDelay(TimeSpan.FromMilliseconds(50), 0).Should().Be(TimeSpan.Zero);
        ListMotion.AppearDelay(TimeSpan.FromMilliseconds(50), 3).Should().Be(ListMotion.Stagger * 3);
    }

    [TestMethod]
    public void AppearDelay_LongBatch_CapsTheStagger() =>
        ListMotion.AppearDelay(TimeSpan.Zero, 40).Should().Be(ListMotion.Stagger * ListMotion.MaxStaggered);

    [TestMethod]
    public void AppearDelay_RowScrolledIntoViewLater_DoesNotAnimate()
    {
        ListMotion.AppearDelay(ListMotion.FreshFor + TimeSpan.FromMilliseconds(1), 0).Should().BeNull();
        ListMotion.AppearDelay(TimeSpan.FromMilliseconds(-5), 0).Should().BeNull();
    }

    [TestMethod]
    public void NextIndexInBatch_CountsRowsAddedTogetherAndRestartsAfterAPause()
    {
        ListMotion.NextIndexInBatch(TimeSpan.FromMilliseconds(2), 4).Should().Be(5);
        ListMotion.NextIndexInBatch(ListMotion.BatchGap + TimeSpan.FromMilliseconds(1), 4).Should().Be(0);
        ListMotion.NextIndexInBatch(TimeSpan.FromMilliseconds(-1), 4).Should().Be(0);
    }
}
