using AwesomeAssertions;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Test.Presentation.Localization;

[TestClass]
public class NotificationTypeTextsTests
{
    [TestMethod]
    [DataRow("Orders")]
    [DataRow("LowBalance")]
    [DataRow("EventReminders")]
    [DataRow("Reactions")]
    [DataRow("Quotes")]
    [DataRow("Achievements")]
    [DataRow("LowStock")]
    [DataRow("AdminAlerts")]
    [DataRow("EventPolls")]
    [DataRow("SaldoTransfers")]
    [DataRow("NewEvents")]
    [DataRow("MonthlyStatement")]
    public void EveryApiType_HasATitleAndADutchDescription(string type)
    {
        NotificationTypeTexts.Title(type).Should().NotBeNullOrWhiteSpace();
        NotificationTypeTexts.Description(type).Should().NotBeEmpty();
    }

    [TestMethod]
    public void AdminAlerts_HasItsDutchTitle() =>
        NotificationTypeTexts.Title("AdminAlerts").Should().Be("Beveiligingsmeldingen (beheer)");

    [TestMethod]
    public void AnUnknownType_ShowsAsItIs()
    {
        NotificationTypeTexts.Title("SomethingNew").Should().Be("SomethingNew");
        NotificationTypeTexts.Description("SomethingNew").Should().BeEmpty();
    }
}
