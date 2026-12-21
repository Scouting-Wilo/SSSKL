using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.TopUps.Queries.GetTopUpInstructions;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.TopUps;

[TestClass]
public class GetTopUpInstructionsHandlerTests
{
    private IGlobalSettingRepository _settings = null!;

    [TestInitialize]
    public void Setup() => _settings = Substitute.For<IGlobalSettingRepository>();

    private void Set(string key, string value) =>
        _settings.GetByKey(key).Returns(new GlobalSetting { Key = key, Value = value });

    private async Task<SSSKL.Contracts.Dto.Api.v1.TopUpInstructionsDto> Handle() =>
        await new GetTopUpInstructionsHandler(_settings).Handle(new GetTopUpInstructionsQuery(), CancellationToken.None);

    [TestMethod]
    public async Task Handle_NothingSet_IsNotConfigured()
    {
        var result = await Handle();

        result.Configured.Should().BeFalse();
        result.Iban.Should().BeNull();
        result.ShowQr.Should().BeFalse();
    }

    [TestMethod]
    public async Task Handle_ReturnsTheSettings_DecodedAndFormatted()
    {
        Set(GlobalSettingsKeys.TopUpInstructions, "Naam &amp; bedrag erbij");
        Set(GlobalSettingsKeys.TopUpIban, "nl91abna0417164300");
        Set(GlobalSettingsKeys.TopUpAccountName, "Scouting Wilo");
        Set(GlobalSettingsKeys.TopUpPaymentLink, "https://bunq.me/wilo");
        Set(GlobalSettingsKeys.TopUpShowQr, "true");

        var result = await Handle();

        result.Configured.Should().BeTrue();
        result.Text.Should().Be("Naam & bedrag erbij");
        result.Iban.Should().Be("NL91 ABNA 0417 1643 00");
        result.AccountName.Should().Be("Scouting Wilo");
        result.PaymentLink.Should().Be("https://bunq.me/wilo");
        result.ShowQr.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("javascript:alert(1)")]
    [DataRow("http://bunq.me/wilo")]
    [DataRow("bunq.me/wilo")]
    public async Task Handle_OnlyHttpsLinks(string link)
    {
        Set(GlobalSettingsKeys.TopUpPaymentLink, link);
        Set(GlobalSettingsKeys.TopUpShowQr, "true");

        var result = await Handle();

        result.PaymentLink.Should().BeNull();
        result.ShowQr.Should().BeFalse();
        result.Configured.Should().BeFalse();
    }
}
