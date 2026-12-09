using SSSKL.Contracts.Services;
using SSSKL.Infrastructure.Services;

namespace SSSKL.Infrastructure.Test.Services;

[TestClass]
public class SecurityAlertTextTests
{
    [TestMethod]
    public void EveryAlert_HasItsOwnDutchSubjectAndText()
    {
        var texts = Enum.GetValues<SecurityAlert>().Select(SmtpEmailSender.DescribeAlert).ToList();

        Assert.HasCount(Enum.GetValues<SecurityAlert>().Length, texts.Select(t => t.Subject).Distinct());
        foreach (var (subject, what) in texts)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(subject));
            Assert.Contains("SSSKL", what);
        }
    }
}
