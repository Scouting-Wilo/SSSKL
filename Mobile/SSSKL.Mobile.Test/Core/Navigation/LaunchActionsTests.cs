using AwesomeAssertions;
using SSSKL.Mobile.Core.Navigation;

namespace SSSKL.Mobile.Test.Core.Navigation;

[TestClass]
public class LaunchActionsTests
{
    private readonly LaunchActions _sut = new();

    [TestMethod]
    [DataRow("pos")]
    [DataRow("orders/saldo")]
    [DataRow("events")]
    [DataRow("events/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [DataRow("chooser")]
    public void Offer_NativePages_AreKeptUntilTaken(string path)
    {
        _sut.Offer(path).Should().BeTrue();

        _sut.TakePending().Should().Be(path);
        _sut.TakePending().Should().BeNull();
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("admin/users")]
    [DataRow("settings?tab=security")]
    [DataRow("https://example.com/whatever")]
    public void Offer_OtherPaths_AreRefused(string? path)
    {
        // Another app can send MainActivity a widget intent: it never reaches the WebView.
        _sut.Offer(path).Should().BeFalse();

        _sut.TakePending().Should().BeNull();
    }

    [TestMethod]
    public void Offer_TheNewestWins()
    {
        _sut.Offer("pos");
        _sut.Offer("events");
        _sut.Offer("admin/users");

        _sut.TakePending().Should().Be("events");
    }

    [TestMethod]
    public void Discard_ForgetsThePendingPage()
    {
        _sut.Offer("orders/saldo");

        _sut.Discard();

        _sut.TakePending().Should().BeNull();
    }

    [TestMethod]
    [DataRow("nl.scoutingwilo.ssskl://open?path=orders/saldo", "orders/saldo")]
    [DataRow("nl.scoutingwilo.ssskl://open?path=orders%2Fsaldo", "orders/saldo")]
    [DataRow("NL.ScoutingWilo.SSSKL://OPEN?path=events/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "events/3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    [DataRow("nl.scoutingwilo.ssskl://open?x=1&path=events", "events")]
    [DataRow("nl.scoutingwilo.ssskl://open", "")]
    public void PathFromUrl_TheWidgetsLinks_GiveTheRoute(string url, string expected)
    {
        LaunchActions.PathFromUrl(new Uri(url)).Should().Be(expected);
    }

    [TestMethod]
    [DataRow("https://ssskl.scoutingwilo.nl/orders/saldo")]
    [DataRow("nl.scoutingwilo.ssskl://other?path=orders/saldo")]
    [DataRow("other://open?path=orders/saldo")]
    public void PathFromUrl_OtherUrls_AreNotTheApps(string url)
    {
        LaunchActions.PathFromUrl(new Uri(url)).Should().BeNull();
    }

    [TestMethod]
    public void PathFromUrl_ARouteThatIsNotNative_IsStillRefusedByOffer()
    {
        var path = LaunchActions.PathFromUrl(new Uri("nl.scoutingwilo.ssskl://open?path=admin/users"));

        _sut.Offer(path).Should().BeFalse();
    }
}
