using AwesomeAssertions;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Test.Core.Navigation;

[TestClass]
public class NativeRoutesTests
{
    [TestMethod]
    [DataRow("pos", NativePage.Pos)]
    [DataRow("/pos", NativePage.Pos)]
    [DataRow("/notifications", NativePage.Notifications)]
    [DataRow("notifications/", NativePage.Notifications)]
    [DataRow("/Notifications?x=1#top", NativePage.Notifications)]
    [DataRow("https://ssskl.scoutingwilo.nl/notifications", NativePage.Notifications)]
    [DataRow("/profile", NativePage.Profile)]
    [DataRow("settings", NativePage.Settings)]
    public void Resolve_NativeRoutes(string path, NativePage expected) =>
        NativeRoutes.Resolve(path).Should().Be(new NativeRoute(expected));

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("  ")]
    [DataRow("/")]
    [DataRow("settings?tab=security")]
    [DataRow("/events/123")]
    [DataRow("admin/notifications")]
    [DataRow("/notifications/extra")]
    public void Resolve_WebOnlyRoutes_ReturnsNull(string? path) =>
        NativeRoutes.Resolve(path).Should().BeNull();

    [TestMethod]
    [DataRow("orders/personal", NativePage.Orders)]
    [DataRow("/personal", NativePage.Orders)]
    [DataRow("orders/saldo", NativePage.TopUps)]
    [DataRow("users", NativePage.SaldoList)]
    [DataRow("leaderboard", NativePage.Leaderboard)]
    [DataRow("stats", NativePage.Stats)]
    [DataRow("/achievements", NativePage.Achievements)]
    [DataRow("about", NativePage.About)]
    [DataRow("discover", NativePage.Discover)]
    [DataRow("/product-wishes", NativePage.ProductWishes)]
    [DataRow("/chooser", NativePage.Chooser)]
    public void Resolve_Phase2Pages(string path, NativePage expected) =>
        NativeRoutes.Resolve(path)!.Page.Should().Be(expected);

    [TestMethod]
    public void Resolve_AchievementDetail_KeepsTheId()
    {
        var id = Guid.NewGuid().ToString();

        NativeRoutes.Resolve($"/achievements/{id}").Should().Be(new NativeRoute(NativePage.AchievementDetail, id));
    }

    [TestMethod]
    public void Resolve_AchievementWithoutGuid_IsWebOnly() =>
        NativeRoutes.Resolve("/achievements/not-a-guid").Should().BeNull();

    [TestMethod]
    [DataRow("stats?userId=AbC-1", NativePage.Stats)]
    [DataRow("/achievements?foo=1&userId=AbC-1", NativePage.Achievements)]
    public void Resolve_UserIdQuery_KeepsItsCase(string path, NativePage expected) =>
        NativeRoutes.Resolve(path).Should().Be(new NativeRoute(expected, UserId: "AbC-1"));

    [TestMethod]
    public void UserProfilePath_RoundTripsTheId()
    {
        var path = NativeRoutes.UserProfilePath("Ab c/1");

        NativeRoutes.Resolve(path).Should().Be(new NativeRoute(NativePage.UserProfile, "Ab c/1"));
    }

    [TestMethod]
    public void Resolve_EventsAndQuotes()
    {
        var id = Guid.NewGuid().ToString();

        NativeRoutes.Resolve("/events").Should().Be(new NativeRoute(NativePage.Events));
        NativeRoutes.Resolve($"/events/{id}").Should().Be(new NativeRoute(NativePage.EventDetail, id));
        NativeRoutes.Resolve("/events/new").Should().Be(new NativeRoute(NativePage.EventEdit));
        NativeRoutes.Resolve($"/events/{id}/edit").Should().Be(new NativeRoute(NativePage.EventEdit, id));
        NativeRoutes.Resolve("/quotes").Should().Be(new NativeRoute(NativePage.Quotes));
        NativeRoutes.Resolve($"/quotes/{id}").Should().Be(new NativeRoute(NativePage.QuoteDetail, id));
    }

    [TestMethod]
    public void Resolve_SaldoTransfer_WithOptionalRecipient()
    {
        NativeRoutes.Resolve("/orders/transfer").Should().Be(new NativeRoute(NativePage.SaldoTransfer));
        NativeRoutes.Resolve("/orders/transfer?to=abc-1").Should().Be(new NativeRoute(NativePage.SaldoTransfer, UserId: "abc-1"));
        NativeRoutes.Resolve(NativeRoutes.SaldoTransferPath).Should().Be(new NativeRoute(NativePage.SaldoTransfer));
    }

    [TestMethod]
    public void Resolve_EventPolls()
    {
        var id = Guid.NewGuid().ToString();

        NativeRoutes.Resolve($"/events/polls/{id}").Should().Be(new NativeRoute(NativePage.EventPollDetail, id));
        NativeRoutes.Resolve($"/events/new?pollId={id}").Should().Be(new NativeRoute(NativePage.EventEdit, PollId: id));
        NativeRoutes.Resolve("/events/new?pollId=nope").Should().Be(new NativeRoute(NativePage.EventEdit));
        // The poll form stays in the SPA.
        NativeRoutes.Resolve("/events/polls/new").Should().BeNull();
        NativeRoutes.Resolve($"/events/polls/{id}/edit").Should().BeNull();
    }

    [TestMethod]
    [DataRow("/events/not-a-guid/edit")]
    [DataRow("/quotes?edit=nope")]
    public void Resolve_Forms_StayInTheSpa(string path) =>
        NativeRoutes.Resolve(path).Should().BeNull();

    [TestMethod]
    public void Resolve_QuoteForm_IsNative()
    {
        const string id = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";
        NativeRoutes.Resolve("/quotes?new=1").Should().Be(new NativeRoute(NativePage.QuoteEdit));
        NativeRoutes.Resolve("/quotes?new").Should().Be(new NativeRoute(NativePage.QuoteEdit));
        NativeRoutes.Resolve($"/quotes?edit={id}").Should().Be(new NativeRoute(NativePage.QuoteEdit, id));
        NativeRoutes.Resolve("/quotes").Should().Be(new NativeRoute(NativePage.Quotes));
    }
}
