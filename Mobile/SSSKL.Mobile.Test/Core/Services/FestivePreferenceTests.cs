using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Core.Services;

[TestClass]
public class FestivePreferenceTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly InMemorySettingsStore _store = new();
    private FestivePreference CreateSut(DateTime localNow)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(localNow, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        return new FestivePreference(_api, _store, time, NullLogger<FestivePreference>.Instance);
    }

    [TestMethod]
    public void IsOn_InTheSeasonByDefault()
    {
        CreateSut(new DateTime(2026, 12, 18)).IsOn.Should().BeTrue();
        CreateSut(new DateTime(2026, 11, 18)).IsOn.Should().BeFalse();
    }

    [TestMethod]
    public void SetEnabled_RemembersTheChoiceAndNotifies()
    {
        // Arrange
        var sut = CreateSut(new DateTime(2026, 12, 18));
        var raised = 0;
        sut.Changed += (_, _) => raised++;

        // Act
        sut.SetEnabled(false);
        sut.SetEnabled(false);

        // Assert
        _store.Values[FestivePreference.EnabledStoreKey].Should().Be("off");
        sut.SeasonActive.Should().BeTrue();
        sut.IsOn.Should().BeFalse();
        raised.Should().Be(1);

        sut.SetEnabled(true);
        _store.Values.Should().NotContainKey(FestivePreference.EnabledStoreKey);
        sut.IsOn.Should().BeTrue();
        raised.Should().Be(2);
    }

    [TestMethod]
    public async Task RefreshAsync_StoresTheAdminsSettingAndNotifiesOnChange()
    {
        // Arrange
        var sut = CreateSut(new DateTime(2026, 7, 1));
        _api.GetGlobalSettingAsync(FestivePreference.SettingKey, Arg.Any<CancellationToken>())
            .Returns(new GlobalSetting(FestivePreference.SettingKey, "on", "2026-07-01"));
        var raised = 0;
        sut.Changed += (_, _) => raised++;

        // Act
        await sut.RefreshAsync();
        await sut.RefreshAsync();

        // Assert
        _store.Values[FestivePreference.ModeStoreKey].Should().Be("on");
        sut.IsOn.Should().BeTrue();
        raised.Should().Be(1);
    }

    [TestMethod]
    public async Task RefreshAsync_AnUnsetSettingIsAutomatic()
    {
        // Arrange
        _store.Set(FestivePreference.ModeStoreKey, "off");
        var sut = CreateSut(new DateTime(2026, 12, 24));
        _api.GetGlobalSettingAsync(FestivePreference.SettingKey, Arg.Any<CancellationToken>()).Returns(Task.FromResult<GlobalSetting?>(null));

        // Act
        await sut.RefreshAsync();

        // Assert
        _store.Values[FestivePreference.ModeStoreKey].Should().Be("auto");
        sut.IsOn.Should().BeTrue();
    }

    [TestMethod]
    public async Task RefreshAsync_KeepsTheLastValueWhenOffline()
    {
        // Arrange
        _store.Set(FestivePreference.ModeStoreKey, "on");
        var sut = CreateSut(new DateTime(2026, 7, 1));
        _api.GetGlobalSettingAsync(FestivePreference.SettingKey, Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));

        // Act
        await sut.RefreshAsync();

        // Assert
        sut.Mode.Should().Be(SSSKL.Mobile.Domain.Seasons.ChristmasThemeMode.On);
        sut.IsOn.Should().BeTrue();
    }

    [TestMethod]
    public void WebValue_TellsTheSpaWhenTheMemberTurnedItOff()
    {
        var sut = CreateSut(new DateTime(2026, 12, 18));
        sut.WebValue.Should().Be("");
        sut.SetEnabled(false);
        sut.WebValue.Should().Be("off");
    }
}
