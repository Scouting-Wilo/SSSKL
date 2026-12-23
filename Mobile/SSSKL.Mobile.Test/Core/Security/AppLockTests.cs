using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Mobile.Core.Security;
using SSSKL.Mobile.Core.Services;

namespace SSSKL.Mobile.Test.Core.Security;

[TestClass]
public class AppLockTests
{
    private readonly Dictionary<string, string> _settings = [];
    private readonly ISettingsStore _store = Substitute.For<ISettingsStore>();
    private readonly IDeviceAuthenticator _device = Substitute.For<IDeviceAuthenticator>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    [TestInitialize]
    public void Setup()
    {
        _store.Get(Arg.Any<string>()).Returns(c => _settings.GetValueOrDefault(c.Arg<string>()));
        _store.When(s => s.Set(Arg.Any<string>(), Arg.Any<string>())).Do(c => _settings[c.ArgAt<string>(0)] = c.ArgAt<string>(1));
        _store.When(s => s.Remove(Arg.Any<string>())).Do(c => _settings.Remove(c.Arg<string>()));
        _device.IsAvailableAsync().Returns(true);
        _device.AuthenticateAsync(Arg.Any<string>()).Returns(true);
    }

    private AppLock Sut() => new(_store, _device, _time);

    private async Task<AppLock> EnabledAsync()
    {
        var sut = Sut();
        (await sut.SetEnabledAsync(true, "aan")).Should().BeTrue();
        return sut;
    }

    [TestMethod]
    public async Task Enable_ChecksThePhoneFirst()
    {
        _device.AuthenticateAsync("aan").Returns(false);
        var sut = Sut();

        (await sut.SetEnabledAsync(true, "aan")).Should().BeFalse();
        sut.IsEnabled.Should().BeFalse();

        _device.AuthenticateAsync("aan").Returns(true);
        (await sut.SetEnabledAsync(true, "aan")).Should().BeTrue();
        sut.IsEnabled.Should().BeTrue();
    }

    [TestMethod]
    public async Task Enable_WithoutAScreenLock_IsRefused()
    {
        _device.IsAvailableAsync().Returns(false);

        (await Sut().SetEnabledAsync(true, "aan")).Should().BeFalse();
        await _device.DidNotReceiveWithAnyArgs().AuthenticateAsync(default!);
    }

    [TestMethod]
    public async Task Disable_NeedsNoCheck()
    {
        var sut = await EnabledAsync();
        _device.ClearReceivedCalls();

        (await sut.SetEnabledAsync(false, "uit")).Should().BeTrue();

        sut.IsEnabled.Should().BeFalse();
        await _device.DidNotReceiveWithAnyArgs().AuthenticateAsync(default!);
    }

    [TestMethod]
    public async Task Start_LocksOnlyWhenEnabled()
    {
        Sut().LockOnStart().Should().BeFalse();
        (await EnabledAsync()).LockOnStart().Should().BeTrue();
    }

    [TestMethod]
    public async Task Resume_LocksAfterTheGracePeriod()
    {
        var sut = await EnabledAsync();

        sut.Backgrounded();
        _time.Advance(AppLock.GracePeriod - TimeSpan.FromSeconds(1));
        sut.Resumed().Should().BeFalse();

        sut.Backgrounded();
        _time.Advance(AppLock.GracePeriod);
        sut.Resumed().Should().BeTrue();
        sut.IsLocked.Should().BeTrue();
    }

    [TestMethod]
    public void Resume_WithoutTheLock_NeverLocks()
    {
        var sut = Sut();
        sut.Backgrounded();
        _time.Advance(TimeSpan.FromHours(1));

        sut.Resumed().Should().BeFalse();
    }

    [TestMethod]
    public async Task Unlock_NeedsTheCheck()
    {
        var sut = await EnabledAsync();
        sut.LockOnStart();
        _device.AuthenticateAsync("open").Returns(false, true);

        (await sut.UnlockAsync("open")).Should().BeFalse();
        sut.IsLocked.Should().BeTrue();
        (await sut.UnlockAsync("open")).Should().BeTrue();
        sut.IsLocked.Should().BeFalse();
    }

    [TestMethod]
    public async Task Unlock_PhoneLostItsScreenLock_Unlocks()
    {
        var sut = await EnabledAsync();
        sut.LockOnStart();
        _device.IsAvailableAsync().Returns(false);

        (await sut.UnlockAsync("open")).Should().BeTrue();
        sut.IsLocked.Should().BeFalse();
    }

    [TestMethod]
    public async Task Reset_Unlocks()
    {
        var sut = await EnabledAsync();
        sut.LockOnStart();

        sut.Reset();

        sut.IsLocked.Should().BeFalse();
        sut.IsEnabled.Should().BeTrue();
    }
}
