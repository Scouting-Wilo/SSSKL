using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Domain.Orders;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Core.Orders;

[TestClass]
public class OrderQueueTests
{
    private const string UserId = "user-1";
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly InMemoryOfflineOrderStore _store = new();
    private readonly FakeNetworkStatus _network = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

    private OrderQueue CreateSut()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = UserId, Saldo = 5m });
        return new OrderQueue(_api, _store, _network, new CurrentUserService(_api), _time, NullLogger<OrderQueue>.Instance);
    }

    private QueuedOrder Order(string key, TimeSpan? age = null) => new()
    {
        Key = key,
        Order = new OrderSubmit([Guid.NewGuid()], [Guid.NewGuid()], 1, false),
        Description = "Bier",
        People = ["Jan"],
        Total = 1.5m,
        CreatedAt = _time.GetUtcNow() - (age ?? TimeSpan.Zero),
    };

    private string?[] SentKeys() => _api.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == nameof(ISssklApi.SubmitOrderAsync))
        .Select(c => (string?)c.GetArguments()[1])
        .ToArray();

    private async Task<OrderQueue> CreateWithQueueAsync(params QueuedOrder[] orders)
    {
        _network.IsOnline = false; // nothing goes while the queue is filled
        var sut = CreateSut();
        await sut.UseUserAsync(UserId);
        foreach (var order in orders)
        {
            (await sut.EnqueueAsync(order)).Should().BeTrue();
        }
        _api.ClearReceivedCalls();
        return sut;
    }

    [TestMethod]
    public void IsConnectionFailure_OnlyWithoutAnAnswer()
    {
        OrderQueue.IsConnectionFailure(new HttpRequestException("offline")).Should().BeTrue();
        OrderQueue.IsConnectionFailure(new TaskCanceledException("timeout")).Should().BeTrue();
        OrderQueue.IsConnectionFailure(new ApiException(HttpStatusCode.ServiceUnavailable, "down")).Should().BeFalse();
        OrderQueue.IsConnectionFailure(new ApiException(HttpStatusCode.Conflict, "saldo")).Should().BeFalse();
    }

    [TestMethod]
    public async Task EnqueueAsync_WithoutAUser_IsRefused()
    {
        var sut = CreateSut();

        (await sut.EnqueueAsync(Order("a"))).Should().BeFalse();
        sut.Items.Should().BeEmpty();
    }

    [TestMethod]
    public async Task EnqueueAsync_KeepsTheOrderOnTheDevice()
    {
        var sut = await CreateWithQueueAsync(Order("a"), Order("b"));

        sut.Items.Select(o => o.Key).Should().Equal("a", "b");
        _store.Queues[UserId].Select(o => o.Key).Should().Equal("a", "b");
        SentKeys().Should().BeEmpty("the device is offline");
    }

    [TestMethod]
    public async Task SendPendingAsync_SendsInOrderWithTheirOwnKeys_AndRefreshesTheSaldo()
    {
        var sut = await CreateWithQueueAsync(Order("a"), Order("b"));
        _network.IsOnline = true; // the connection returns: that alone sends the queue

        SentKeys().Should().Equal("a", "b");
        sut.Items.Should().BeEmpty();
        _store.Queues[UserId].Should().BeEmpty();
        await _api.Received(1).GetMeAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task SendPendingAsync_NoConnection_StopsAndTriesAgainLaterWithTheSameKey()
    {
        var sut = await CreateWithQueueAsync(Order("a"), Order("b"));
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(
            _ => Task.FromException<OrderPlaced?>(new HttpRequestException("offline")),
            _ => Task.FromResult<OrderPlaced?>(null));

        _network.IsOnline = true;

        SentKeys().Should().Equal(["a"], "the orders behind it wait");
        sut.Items.Select(o => o.Key).Should().Equal("a", "b");

        // Act: the first retry comes after the first back-off delay.
        _time.Advance(OrderQueuePolicy.RetryDelays[0] - TimeSpan.FromSeconds(1));
        SentKeys().Should().HaveCount(1);
        _time.Advance(TimeSpan.FromSeconds(1));

        SentKeys().Should().Equal("a", "a", "b");
        sut.Items.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SendPendingAsync_BacksOffLongerAfterEveryFailure()
    {
        await CreateWithQueueAsync(Order("a"));
        _api.SubmitOrderAsync(default!, default, default).ThrowsAsyncForAnyArgs(new ApiException(HttpStatusCode.BadGateway, "down"));

        _network.IsOnline = true;
        _time.Advance(OrderQueuePolicy.RetryDelays[0]);
        SentKeys().Should().HaveCount(2, "a 5xx is tried again");

        _time.Advance(OrderQueuePolicy.RetryDelays[0]);
        SentKeys().Should().HaveCount(2, "the second wait is longer");
        _time.Advance(OrderQueuePolicy.RetryDelays[1] - OrderQueuePolicy.RetryDelays[0]);
        SentKeys().Should().HaveCount(3);
    }

    [TestMethod]
    public async Task SendPendingAsync_Refused_KeepsItAsFailedAndSendsTheRest()
    {
        var sut = await CreateWithQueueAsync(Order("a"), Order("b"));
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(
            _ => Task.FromException<OrderPlaced?>(new ApiException(HttpStatusCode.Conflict, "Onvoldoende saldo")),
            _ => Task.FromResult<OrderPlaced?>(null));

        _network.IsOnline = true;

        SentKeys().Should().Equal("a", "b");
        var failed = sut.Items.Should().ContainSingle().Subject;
        failed.Key.Should().Be("a");
        failed.FailureMessage.Should().Be("Onvoldoende saldo");
        _store.Queues[UserId].Single().FailureMessage.Should().Be("Onvoldoende saldo", "a failure is never dropped");

        // Never sent again by itself.
        _time.Advance(TimeSpan.FromHours(1));
        await sut.SendPendingAsync();
        SentKeys().Should().HaveCount(2);
    }

    [TestMethod]
    public async Task SendPendingAsync_Unauthorized_WaitsForTheNextSignIn()
    {
        var sut = await CreateWithQueueAsync(Order("a"), Order("b"));
        _api.SubmitOrderAsync(default!, default, default).ThrowsAsyncForAnyArgs(new ApiException(HttpStatusCode.Unauthorized, "Unauthorized"));

        _network.IsOnline = true;
        _time.Advance(TimeSpan.FromMinutes(30));

        SentKeys().Should().Equal("a");
        sut.IsWaitingForSignIn.Should().BeTrue();
        sut.Items.Should().HaveCount(2);

        // Act: signed out and in again.
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(Task.FromResult<OrderPlaced?>(null));
        sut.Unload();
        await sut.UseUserAsync(UserId);

        SentKeys().Should().Equal("a", "a", "b");
        sut.Items.Should().BeEmpty();
    }

    [TestMethod]
    public async Task SendPendingAsync_TooOld_IsNotSentAutomatically_ButCanBeRetriedByHand()
    {
        var sut = await CreateWithQueueAsync(Order("old", TimeSpan.FromHours(37)), Order("new"));

        _network.IsOnline = true;

        SentKeys().Should().Equal("new");
        sut.Items.Select(o => o.Key).Should().Equal("old");
        OrderQueuePolicy.IsStale(sut.Items[0], sut.Now).Should().BeTrue();

        // Act
        var result = await sut.RetryAsync("old");

        result.Should().Be(QueuedOrderResult.Sent);
        SentKeys().Should().Equal("new", "old");
        sut.Items.Should().BeEmpty();
    }

    [TestMethod]
    public async Task RetryAsync_RefusedAgain_KeepsTheNewMessage()
    {
        var sut = await CreateWithQueueAsync(Order("a"));
        _api.SubmitOrderAsync(default!, default, default).ReturnsForAnyArgs(
            _ => Task.FromException<OrderPlaced?>(new ApiException(HttpStatusCode.Conflict, "Onvoldoende saldo")),
            _ => Task.FromException<OrderPlaced?>(new ApiException(HttpStatusCode.BadRequest, "Product bestaat niet meer")));
        _network.IsOnline = true;

        var result = await sut.RetryAsync("a");

        result.Should().Be(QueuedOrderResult.Refused);
        sut.Items.Single().FailureMessage.Should().Be("Product bestaat niet meer");
        SentKeys().Should().Equal("a", "a");
    }

    [TestMethod]
    public async Task SendPendingAsync_Offline_DoesNotTry_UnlessByHand()
    {
        var sut = await CreateWithQueueAsync(Order("a"));

        (await sut.SendPendingAsync()).Should().Be(0);
        SentKeys().Should().BeEmpty();

        (await sut.SendPendingAsync(manual: true)).Should().Be(1);
        SentKeys().Should().Equal("a");
    }

    [TestMethod]
    public async Task RemoveAsync_DropsTheOrderWithoutSendingIt()
    {
        var sut = await CreateWithQueueAsync(Order("a"), Order("b"));

        await sut.RemoveAsync("a");

        sut.Items.Select(o => o.Key).Should().Equal("b");
        _store.Queues[UserId].Select(o => o.Key).Should().Equal("b");
        SentKeys().Should().BeEmpty();
    }

    [TestMethod]
    public async Task UseUserAsync_LoadsThatUsersQueueAndSendsIt()
    {
        _store.Queues[UserId] = [Order("stored")];
        _store.Queues["someone-else"] = [Order("theirs")];
        var sut = CreateSut();

        await sut.UseUserAsync(UserId);

        SentKeys().Should().Equal("stored");
        _store.Queues["someone-else"].Should().ContainSingle("another user's queue is left alone");
    }

    [TestMethod]
    public async Task Unload_ForgetsTheQueueButKeepsItOnTheDevice()
    {
        var sut = await CreateWithQueueAsync(Order("a"));

        sut.Unload();

        sut.Items.Should().BeEmpty();
        sut.UserId.Should().BeNull();
        _store.Queues[UserId].Should().ContainSingle();
    }
}
