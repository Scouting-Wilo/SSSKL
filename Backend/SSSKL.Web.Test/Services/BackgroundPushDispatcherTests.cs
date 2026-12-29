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
    private ServiceProvider _services = null!;
    private BackgroundWorkQueue _queue = null!;

    [TestInitialize]
    public void Initialize()
    {
        _services = new ServiceCollection()
            .AddSingleton(_webPush)
            .AddSingleton(_nativePush)
            .BuildServiceProvider();
        _queue = new BackgroundWorkQueue(_services.GetRequiredService<IServiceScopeFactory>(), NullLogger<BackgroundWorkQueue>.Instance);
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        _queue.Dispose();
        await _services.DisposeAsync();
    }

    private BackgroundPushDispatcher CreateSut() => new(_queue, NullLogger<BackgroundPushDispatcher>.Instance);

    [TestMethod]
    public async Task DispatchAsync_ReturnsBeforeSending_AndTheQueueSendsOnStop()
    {
        await CreateSut().DispatchAsync(["a", "b"], "Titel", "Bericht", "/pos");
        await _webPush.DidNotReceiveWithAnyArgs().SendNotificationAsync(default!, default!, default!, default);

        await _queue.StartAsync(CancellationToken.None);
        await _queue.StopAsync(CancellationToken.None);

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

        await CreateSut().SendAsync(_services, ["a", "b"], "Titel", "Bericht", null);

        await _webPush.Received(1).SendNotificationAsync("b", "Titel", "Bericht", null);
        await _nativePush.Received(1).SendNotificationAsync("b", "Titel", "Bericht", null);
    }

    [TestMethod]
    public async Task DispatchAsync_AfterStop_DropsTheWorkWithoutThrowing()
    {
        await _queue.StartAsync(CancellationToken.None);
        await _queue.StopAsync(CancellationToken.None);

        var dispatch = () => CreateSut().DispatchAsync(["a"], "Titel", "Bericht", null);

        await dispatch.Should().NotThrowAsync();
        await _webPush.DidNotReceiveWithAnyArgs().SendNotificationAsync(default!, default!, default!, default);
    }

    [TestMethod]
    public async Task Queue_FailingWork_DoesNotStopTheNextWork()
    {
        var ran = false;
        _queue.TryEnqueue("fails", _ => throw new InvalidOperationException("boom"));
        _queue.TryEnqueue("runs", _ => { ran = true; return Task.CompletedTask; });

        await _queue.StartAsync(CancellationToken.None);
        await _queue.StopAsync(CancellationToken.None);

        ran.Should().BeTrue();
    }
}
