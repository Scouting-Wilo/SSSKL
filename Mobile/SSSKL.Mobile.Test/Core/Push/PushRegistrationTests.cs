using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Auth;
using SSSKL.Mobile.Core.Push;
using SSSKL.Mobile.Domain.Auth;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Core.Push;

[TestClass]
public class PushRegistrationTests
{
    private readonly IPushPlatform _platform = Substitute.For<IPushPlatform>();
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly InMemorySettingsStore _settings = new();
    private InMemoryTokenStore _tokens = null!;

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Setup()
    {
        _platform.Platform.Returns("Android");
        _platform.IsAvailable.Returns(true);
        _platform.RequestPermissionAsync().Returns(true);
        _platform.GetTokenAsync(Arg.Any<CancellationToken>()).Returns("tok-1");
        _tokens = new InMemoryTokenStore(new TokenSet("access", "refresh"));
    }

    private PushRegistration CreateSut() => new(_platform, _api,
        new AuthSession(_tokens, Substitute.For<ITokenRefresher>(), NullLogger<AuthSession>.Instance),
        _settings, NullLogger<PushRegistration>.Instance);

    [TestMethod]
    public async Task Register_SendsTheTokenAndRemembersIt()
    {
        await CreateSut().RegisterAsync(TestContext.CancellationToken);

        await _api.Received(1).RegisterDeviceAsync(new DeviceRegistration("tok-1", "Android"), Arg.Any<CancellationToken>());
        _settings.Get(PushRegistration.TokenKey).Should().Be("tok-1");
    }

    [TestMethod]
    public async Task Register_PermissionRefused_SendsNothing()
    {
        _platform.RequestPermissionAsync().Returns(false);

        await CreateSut().RegisterAsync(TestContext.CancellationToken);

        await _platform.DidNotReceiveWithAnyArgs().GetTokenAsync(default);
        await _api.DidNotReceiveWithAnyArgs().RegisterDeviceAsync(default!, default);
    }

    [TestMethod]
    public async Task Register_NoPushInThisBuild_StillAsksButGetsNoToken()
    {
        _platform.IsAvailable.Returns(false);

        await CreateSut().RegisterAsync(TestContext.CancellationToken);

        await _platform.Received(1).RequestPermissionAsync();
        await _platform.DidNotReceiveWithAnyArgs().GetTokenAsync(default);
    }

    [TestMethod]
    public async Task GetPermission_NotAllowed_IsNotAskedUntilTheAppAsked()
    {
        _platform.AreNotificationsAllowedAsync().Returns(false);
        _platform.RequestPermissionAsync().Returns(false);
        var sut = CreateSut();

        (await sut.GetPermissionAsync()).Should().Be(PushPermission.NotAsked);
        (await sut.RequestPermissionAsync()).Should().Be(PushPermission.Blocked);
        (await sut.GetPermissionAsync()).Should().Be(PushPermission.Blocked);

        _platform.AreNotificationsAllowedAsync().Returns(true);
        (await sut.GetPermissionAsync()).Should().Be(PushPermission.Allowed);
    }

    [TestMethod]
    public async Task Register_ApiFails_DoesNotThrow()
    {
        _api.RegisterDeviceAsync(Arg.Any<DeviceRegistration>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));

        await CreateSut().Invoking(s => s.RegisterAsync(TestContext.CancellationToken)).Should().NotThrowAsync();
        _settings.Get(PushRegistration.TokenKey).Should().BeNull();
    }

    [TestMethod]
    public async Task TokenChanged_WhileSignedIn_RegistersTheNewToken()
    {
        _ = CreateSut();

        _platform.TokenChanged += Raise.Event<EventHandler<string>>(_platform, "tok-2");

        await _api.Received(1).RegisterDeviceAsync(new DeviceRegistration("tok-2", "Android"), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task TokenChanged_SignedOut_IsIgnored()
    {
        _tokens = new InMemoryTokenStore();
        _ = CreateSut();

        _platform.TokenChanged += Raise.Event<EventHandler<string>>(_platform, "tok-2");

        await _api.DidNotReceiveWithAnyArgs().RegisterDeviceAsync(default!, default);
    }

    [TestMethod]
    public async Task Unregister_RemovesTheStoredToken_EvenWhenTheApiFails()
    {
        _settings.Set(PushRegistration.TokenKey, "tok-1");
        _api.UnregisterDeviceAsync("tok-1", Arg.Any<CancellationToken>()).ThrowsAsync(new ApiException(System.Net.HttpStatusCode.Unauthorized, "x"));

        await CreateSut().UnregisterAsync();

        await _api.Received(1).UnregisterDeviceAsync("tok-1", Arg.Any<CancellationToken>());
        _settings.Get(PushRegistration.TokenKey).Should().BeNull();
    }

    [TestMethod]
    public async Task Unregister_NothingRegistered_CallsNothing()
    {
        await CreateSut().UnregisterAsync();

        await _api.DidNotReceiveWithAnyArgs().UnregisterDeviceAsync(default!, default);
    }
}
