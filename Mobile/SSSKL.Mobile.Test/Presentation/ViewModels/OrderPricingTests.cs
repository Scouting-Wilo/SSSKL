using AwesomeAssertions;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class OrderPricingTests
{
    [TestMethod]
    public void Calculate_NothingSelected_ReturnsNull()
    {
        OrderPricing.Calculate([], 1, 1, false).Should().BeNull();
        OrderPricing.Calculate([1m], 0, 1, false).Should().BeNull();
    }

    [TestMethod]
    public void Calculate_NoSplit_EveryoneBuysTheFullAmount() =>
        OrderPricing.Calculate([1.25m, 0.50m], 2, 3, false).Should().Be(new OrderSummary(5.25m, 10.50m));

    [TestMethod]
    public void Calculate_Split_RoundsEachProductUpPerPerson() =>
        // 1.00 / 3 = 0.333.. -> 0.34 per person, times 2
        OrderPricing.Calculate([1.00m], 3, 2, true).Should().Be(new OrderSummary(0.68m, 2.04m));

    [TestMethod]
    public void Calculate_SplitWithOneUser_IsIgnored() =>
        OrderPricing.Calculate([1.00m], 1, 1, true).Should().Be(new OrderSummary(1.00m, 1.00m));

    [TestMethod]
    public void Calculate_AmountPerProduct_MultipliesEachProduct() =>
        // (2 × 1.25 + 1 × 0.50) per person, split over 2: 0.63 × 2 + 0.25 = 1.51 each
        OrderPricing.Calculate([(1.25m, 2), (0.50m, 1)], 2, true).Should().Be(new OrderSummary(1.51m, 3.02m));
}
