using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Services.Push;

namespace SSSKL.Infrastructure.Test.Services.Push;

[TestClass]
public class NativePushServiceTests
{
    private IDevicePushTokenRepository _tokens = null!;
    private IPlatformPushSender _android = null!;
    private IPlatformPushSender _ios = null!;
    private NativePushService _sut = null!;

    [TestInitialize]
    public void Init()
    {
        _tokens = Substitute.For<IDevicePushTokenRepository>();
        _android = Substitute.For<IPlatformPushSender>();
        _android.Platform.Returns(DevicePlatform.Android);
        _android.IsConfigured.Returns(true);
        _ios = Substitute.For<IPlatformPushSender>();
        _ios.Platform.Returns(DevicePlatform.Ios);
        _ios.IsConfigured.Returns(true);
        _sut = new NativePushService(_tokens, [_android, _ios], NullLogger<NativePushService>.Instance);
    }

    private void GivenTokens(params (string Token, DevicePlatform Platform)[] tokens) =>
        _tokens.GetForUser("u1").Returns(tokens.Select(t => new DevicePushToken { UserId = "u1", Token = t.Token, Platform = t.Platform }).ToList());

    [TestMethod]
    public async Task Send_SplitsTokensPerPlatform_AndRemovesRejectedOnes()
    {
        GivenTokens(("a1", DevicePlatform.Android), ("a2", DevicePlatform.Android), ("i1", DevicePlatform.Ios));
        _android.SendAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<NativePushMessage>(), Arg.Any<CancellationToken>())
            .Returns(["a2"]);
        _ios.SendAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<NativePushMessage>(), Arg.Any<CancellationToken>())
            .Returns([]);

        await _sut.SendNotificationAsync("u1", "T", "B", "/x");

        await _android.Received(1).SendAsync(Arg.Is<IReadOnlyList<string>>(t => t.Count == 2 && t[0] == "a1" && t[1] == "a2"),
            new NativePushMessage("T", "B", "/x"), Arg.Any<CancellationToken>());
        await _ios.Received(1).SendAsync(Arg.Is<IReadOnlyList<string>>(t => t.Single() == "i1"), Arg.Any<NativePushMessage>(), Arg.Any<CancellationToken>());
        await _tokens.Received(1).DeleteTokens(Arg.Is<IEnumerable<string>>(t => t.Single() == "a2"));
    }

    [TestMethod]
    public async Task Send_PlatformWithoutCredentials_IsSkipped()
    {
        GivenTokens(("i1", DevicePlatform.Ios));
        _ios.IsConfigured.Returns(false);

        await _sut.SendNotificationAsync("u1", "T", "B");

        await _ios.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default);
        await _tokens.DidNotReceiveWithAnyArgs().DeleteTokens(default!);
    }

    [TestMethod]
    public async Task Send_SenderThrows_DoesNotThrow_AndOtherPlatformStillSends()
    {
        GivenTokens(("a1", DevicePlatform.Android), ("i1", DevicePlatform.Ios));
        _android.SendAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<NativePushMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("down"));
        _ios.SendAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<NativePushMessage>(), Arg.Any<CancellationToken>())
            .Returns([]);

        await _sut.Invoking(s => s.SendNotificationAsync("u1", "T", "B")).Should().NotThrowAsync();

        await _ios.ReceivedWithAnyArgs(1).SendAsync(default!, default!, default);
    }

    [TestMethod]
    public async Task Send_RepositoryThrows_DoesNotThrow()
    {
        _tokens.GetForUser("u1").ThrowsAsync(new InvalidOperationException("db"));

        await _sut.Invoking(s => s.SendNotificationAsync("u1", "T", "B")).Should().NotThrowAsync();
    }
}
