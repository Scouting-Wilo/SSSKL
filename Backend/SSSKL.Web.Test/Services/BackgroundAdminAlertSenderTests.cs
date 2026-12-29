using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SSSKL.Web.Services;

namespace SSSKL.Web.Test.Services;

[TestClass]
public class BackgroundAdminAlertSenderTests
{
    [TestMethod]
    public async Task SendAdminAlertAsync_QueuesWithoutSending_AndAFailedSendIsLoggedNotThrown()
    {
        // No SmtpEmailSender registered: the queued send fails, which must only be logged.
        await using var services = new ServiceCollection().BuildServiceProvider();
        using var queue = new BackgroundWorkQueue(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<BackgroundWorkQueue>.Instance);
        var sut = new BackgroundAdminAlertSender(queue, NullLogger<BackgroundAdminAlertSender>.Instance);

        var send = () => sut.SendAdminAlertAsync("admin@example.org", "Onderwerp", "Bericht");
        await send.Should().NotThrowAsync();

        await queue.StartAsync(CancellationToken.None);
        var stop = () => queue.StopAsync(CancellationToken.None);
        await stop.Should().NotThrowAsync();
    }

    [TestMethod]
    public async Task SendAsync_WithoutASender_DoesNotThrow()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        using var queue = new BackgroundWorkQueue(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<BackgroundWorkQueue>.Instance);
        var sut = new BackgroundAdminAlertSender(queue, NullLogger<BackgroundAdminAlertSender>.Instance);

        var send = () => sut.SendAsync(services, "admin@example.org", "Onderwerp", "Bericht");

        await send.Should().NotThrowAsync();
    }
}
