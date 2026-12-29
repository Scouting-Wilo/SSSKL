using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Contracts.Services;
using SSSKL.Web.Services;

namespace SSSKL.Web.Test.Services;

[TestClass]
public class BackgroundPushDispatcherTests
{
    private readonly IWebPushService _webPush = Substitute.For<IWebPushService>();
    private readonly INativePushService _nativePush = Substitute.For<INativePushService>();

    private BackgroundPushDispatcher CreateSut()
    {
        var services = new ServiceCollection()
            .AddSingleton(_webPush)
            .AddSingleton(_nativePush)
            .BuildServiceProvider();
        return new BackgroundPushDispatcher(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<BackgroundPushDispatcher>.Instance);
    }

    [TestMethod]
    public async Task DispatchAsync_ReturnsBeforeSending_AndTheQueueSendsOnStop()
    {
        var sut = CreateSut();

        await sut.DispatchAsync(["a", "b"], "Titel", "Bericht", "/pos");
        await _webPush.DidNotReceiveWithAnyArgs().SendNotificationAsync(default!, default!, default!, default);

        await sut.StartAsync(CancellationToken.None);
        await sut.StopAsync(CancellationToken.None);

        await _webPush.Received(1).SendNotificationAsync("a", "Titel", "Bericht", "/pos");
        await _webPush.Received(1).SendNotificationAsync("b", "Titel", "Bericht", "/pos");
        await _nativePush.Received(1).SendNotificationAsync("a", "Titel", "Bericht", "/pos");
        await _nativePush.Received(1).SendNotificationAsync("b", "Titel", "Bericht", "/pos");
    }

    [TestMethod]
    public async Task SendAsync_OneUsersFailure_DoesNotStopTheOthers()
    {
        _webPush.SendNotificationAsync("a", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>())
            .ThrowsAsync(new HttpRequestException("push service down"));
        var sut = CreateSut();

        await sut.SendAsync(new BackgroundPushDispatcher.PushJob(["a", "b"], "Titel", "Bericht", null));

        await _webPush.Received(1).SendNotificationAsync("b", "Titel", "Bericht", null);
        await _nativePush.Received(1).SendNotificationAsync("b", "Titel", "Bericht", null);
    }

    [TestMethod]
    public async Task DispatchAsync_AfterStop_DropsTheJobWithoutThrowing()
    {
        var sut = CreateSut();
        await sut.StartAsync(CancellationToken.None);
        await sut.StopAsync(CancellationToken.None);

        var dispatch = () => sut.DispatchAsync(["a"], "Titel", "Bericht", null);

        await dispatch.Should().NotThrowAsync();
        await _webPush.DidNotReceiveWithAnyArgs().SendNotificationAsync(default!, default!, default!, default);
    }
}
