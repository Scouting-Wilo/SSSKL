using System.Globalization;
using AwesomeAssertions;
using SSSKL.Mobile.Core.Widgets;

namespace SSSKL.Mobile.Test.Core.Widgets;

[TestClass]
public class HomeWidgetSnapshotTests
{
    private static readonly HomeWidgetEvent Kamp = new(
        Guid.Parse("3f2504e0-4f89-11d3-9a0c-0305e82c3301"), "Kamp",
        new DateTime(2026, 11, 14, 19, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 14, 23, 0, 0, DateTimeKind.Utc));

    [TestMethod]
    public void Entries_RoundTrip()
    {
        var snapshot = new HomeWidgetSnapshot(-12.35m, new DateTime(2026, 11, 11, 13, 3, 0, DateTimeKind.Utc), Kamp);

        var entries = snapshot.ToEntries();
        var read = HomeWidgetSnapshot.FromEntries(key => entries.GetValueOrDefault(key));

        read.Should().Be(snapshot);
        read!.UpdatedUtc.Kind.Should().Be(DateTimeKind.Utc);
    }

    [TestMethod]
    public void Entries_WithoutEvent_HaveNoEventKeys()
    {
        var snapshot = new HomeWidgetSnapshot(5m, new DateTime(2026, 11, 11, 13, 3, 0, DateTimeKind.Utc), null);

        var entries = snapshot.ToEntries();

        entries.Keys.Should().BeEquivalentTo(HomeWidgetSnapshot.SaldoKey, HomeWidgetSnapshot.UpdatedKey);
        HomeWidgetSnapshot.FromEntries(key => entries.GetValueOrDefault(key)).Should().Be(snapshot);
    }

    [TestMethod]
    public void Entries_AreCultureInvariant()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            var entries = new HomeWidgetSnapshot(1234.5m, DateTime.UtcNow, null).ToEntries();

            entries[HomeWidgetSnapshot.SaldoKey].Should().Be("1234.5");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void Entries_UnspecifiedTimes_AreUtc()
    {
        // The API sends UTC without an offset.
        var snapshot = new HomeWidgetSnapshot(1m, new DateTime(2026, 11, 11, 13, 3, 0), null);

        var read = HomeWidgetSnapshot.FromEntries(key => snapshot.ToEntries().GetValueOrDefault(key));

        read!.UpdatedUtc.Should().Be(new DateTime(2026, 11, 11, 13, 3, 0, DateTimeKind.Utc));
    }

    [TestMethod]
    public void FromEntries_NothingStored_IsNull() =>
        HomeWidgetSnapshot.FromEntries(_ => null).Should().BeNull();

    [TestMethod]
    public void FromEntries_Unreadable_IsNull()
    {
        var entries = new Dictionary<string, string> { [HomeWidgetSnapshot.SaldoKey] = "veel", [HomeWidgetSnapshot.UpdatedKey] = "1" };

        HomeWidgetSnapshot.FromEntries(key => entries.GetValueOrDefault(key)).Should().BeNull();
    }

    [TestMethod]
    public void FromEntries_IncompleteEvent_IsLeftOut()
    {
        var entries = new Dictionary<string, string>(new HomeWidgetSnapshot(1m, DateTime.UtcNow, Kamp).ToEntries());
        entries.Remove(HomeWidgetSnapshot.EventEndKey);

        HomeWidgetSnapshot.FromEntries(key => entries.GetValueOrDefault(key))!.NextEvent.Should().BeNull();
    }

    [TestMethod]
    public void EventPath_IsTheEventPage() =>
        Kamp.Path.Should().Be("events/3f2504e0-4f89-11d3-9a0c-0305e82c3301");
}
