using AwesomeAssertions;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SSSKL.Application.Events;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Events;

namespace SSSKL.Application.Test.Events;

[TestClass]
public class DomainEventDispatcherTests
{
    private sealed class RecordingHandler : INotificationHandler<OrderPlacedEvent>
    {
        public List<OrderPlacedEvent> Received { get; } = [];

        public ValueTask Handle(OrderPlacedEvent notification, CancellationToken cancellationToken)
        {
            Received.Add(notification);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ThrowingHandler : INotificationHandler<OrderPlacedEvent>
    {
        public ValueTask Handle(OrderPlacedEvent notification, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("boom");
    }

    private static OrderPlacedEvent CreateEvent() =>
        new(new Order { User = new ApplicationUser { Id = "user" } });

    private static ValueTask PublishAsync(params INotificationHandler<OrderPlacedEvent>[] handlers) =>
        new ResilientNotificationPublisher(NullLogger<ResilientNotificationPublisher>.Instance)
            .Publish(new NotificationHandlers<OrderPlacedEvent>(handlers, isArray: true), CreateEvent(), CancellationToken.None);

    [TestMethod]
    public async Task DispatchAsync_PublishesTheEventInANewScope()
    {
        var publisher = Substitute.For<IPublisher>();
        var services = new ServiceCollection();
        services.AddScoped(_ => publisher);
        await using var provider = services.BuildServiceProvider();
        var sut = new DomainEventDispatcher(provider.GetRequiredService<IServiceScopeFactory>());
        var domainEvent = CreateEvent();

        await sut.DispatchAsync(domainEvent);

        await publisher.Received(1).Publish(domainEvent, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Publish_InvokesEveryHandler()
    {
        var first = new RecordingHandler();
        var second = new RecordingHandler();

        await PublishAsync(first, second);

        first.Received.Should().ContainSingle();
        second.Received.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Publish_WhenHandlerThrows_StillInvokesOtherHandlersAndDoesNotThrow()
    {
        var second = new RecordingHandler();

        var act = async () => await PublishAsync(new ThrowingHandler(), second);

        await act.Should().NotThrowAsync();
        second.Received.Should().ContainSingle();
    }
}
