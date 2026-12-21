using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Shared;

[TestClass]
public class FeatureSwitchesTests
{
    private readonly IGlobalSettingsCache _settings = Substitute.For<IGlobalSettingsCache>();

    private FeatureSwitches Sut(string? value)
    {
        _settings.GetAsync(GlobalSettingsKeys.DisabledFeatures, Arg.Any<CancellationToken>())
            .Returns(value is null ? null : new GlobalSetting { Key = GlobalSettingsKeys.DisabledFeatures, Value = value });
        return new FeatureSwitches(_settings);
    }

    [TestMethod]
    public async Task NotSet_EverythingIsOn()
    {
        var sut = Sut(null);

        (await sut.GetDisabledAsync()).Should().BeEmpty();
        (await sut.IsEnabledAsync(AppFeatures.Quotes)).Should().BeTrue();
    }

    [TestMethod]
    public async Task ReadsTheList_IgnoringCaseSpacesAndUnknownNames()
    {
        var sut = Sut(" Quotes, chooser ,,wishlist");

        (await sut.GetDisabledAsync()).Should().BeEquivalentTo([AppFeatures.Quotes, AppFeatures.Chooser]);
        (await sut.IsEnabledAsync(AppFeatures.Quotes)).Should().BeFalse();
        (await sut.IsEnabledAsync("QUOTES")).Should().BeFalse();
        (await sut.IsEnabledAsync(AppFeatures.Events)).Should().BeTrue();
    }

    [TestMethod]
    public async Task EventsOff_SwitchesDatePollsOffToo()
    {
        var sut = Sut("events");

        (await sut.GetDisabledAsync()).Should().BeEquivalentTo([AppFeatures.Events, AppFeatures.EventPolls]);
        (await sut.IsEnabledAsync(AppFeatures.EventPolls)).Should().BeFalse();
    }
}
