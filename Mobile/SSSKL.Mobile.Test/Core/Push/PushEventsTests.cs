using AwesomeAssertions;
using SSSKL.Mobile.Core.Push;

namespace SSSKL.Mobile.Test.Core.Push;

[TestClass]
public class PushEventsTests
{
    [TestMethod]
    public void ReportOpened_KeepsTheLinkUntilTaken()
    {
        var sut = new PushEvents();
        string? seen = null;
        sut.Opened += (_, url) => seen = url;

        sut.ReportOpened("/events/1");

        seen.Should().Be("/events/1");
        sut.TakePendingOpen().Should().Be("/events/1");
        sut.TakePendingOpen().Should().BeNull();
    }

    [TestMethod]
    public void ReportOpened_WithoutLink_IsIgnored()
    {
        var sut = new PushEvents();

        sut.ReportOpened(" ");

        sut.TakePendingOpen().Should().BeNull();
    }

    [TestMethod]
    public void ReportReceived_RaisesReceived()
    {
        var sut = new PushEvents();
        var raised = false;
        sut.Received += (_, _) => raised = true;

        sut.ReportReceived();

        raised.Should().BeTrue();
    }
}
