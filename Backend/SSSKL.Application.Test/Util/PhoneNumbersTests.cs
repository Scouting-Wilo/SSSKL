using AwesomeAssertions;
using SSSKL.Application.Util;

namespace SSSKL.Application.Test.Util;

[TestClass]
public class PhoneNumbersTests
{
    [TestMethod]
    [DataRow("06 12345678", "+31612345678")]
    [DataRow("0612345678", "+31612345678")]
    [DataRow("06-1234 5678", "+31612345678")]
    [DataRow("+31 6 12345678", "+31612345678")]
    [DataRow("+31 (0)6 12345678", "+31612345678")]
    [DataRow("0031612345678", "+31612345678")]
    [DataRow("010 123 4567", "+31101234567")]
    [DataRow("+32 470 12 34 56", "+32470123456")]
    [DataRow("+44 7700 900123", "+447700900123")]
    public void Normalize_GivesE164(string input, string expected)
    {
        PhoneNumbers.Normalize(input).Should().Be(expected);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void Normalize_WhenEmpty_ReturnsNull(string? input)
    {
        PhoneNumbers.Normalize(input).Should().BeNull();
    }

    [TestMethod]
    [DataRow("123")]
    [DataRow("612345678")]
    [DataRow("06 1234567")]
    [DataRow("06 123456789")]
    [DataRow("+0612345678")]
    [DataRow("06 1234 567a")]
    [DataRow("+1234567890123456")]
    public void Normalize_WhenNoPhoneNumber_Throws(string input)
    {
        var act = () => PhoneNumbers.Normalize(input);

        act.Should().Throw<ArgumentException>().WithMessage(PhoneNumbers.InvalidMessage);
    }

    [TestMethod]
    public void ToWhatsAppId_DropsThePlus()
    {
        PhoneNumbers.ToWhatsAppId("+31612345678").Should().Be("31612345678");
    }
}
