using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using NSubstitute;
using SSSKL.Application.Features.Users.Commands.DismissOnboarding;
using SSSKL.Application.Features.Users.Queries.GetOnboarding;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Users;

[TestClass]
public class OnboardingHandlerTests
{
    private UserManager<ApplicationUser> _userManager = null!;
    private IPushSubscriptionRepository _subscriptions = null!;
    private IDevicePushTokenRepository _tokens = null!;
    private ApplicationUser _user = null!;

    [TestInitialize]
    public void Init()
    {
        _userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
        _subscriptions = Substitute.For<IPushSubscriptionRepository>();
        _tokens = Substitute.For<IDevicePushTokenRepository>();
        _user = new ApplicationUser { Id = "u1", UserName = "nieuw" };
        _userManager.FindByIdAsync("u1").Returns(_user);
        _userManager.GetPasskeysAsync(_user).Returns([]);
        _subscriptions.GetForUser("u1").Returns([]);
        _tokens.GetForUser("u1").Returns([]);
    }

    private async Task<Contracts.Dto.Api.v1.OnboardingDto> Get(string id = "u1") =>
        await new GetOnboardingHandler(_userManager, _subscriptions, _tokens).Handle(new GetOnboardingQuery(id), CancellationToken.None);

    [TestMethod]
    public async Task NewMember_HasNothingDone()
    {
        var dto = await Get();

        dto.HasPasskey.Should().BeFalse();
        dto.HasPush.Should().BeFalse();
        dto.HasProfilePicture.Should().BeFalse();
        dto.HasCalendarFeed.Should().BeFalse();
        dto.Dismissed.Should().BeFalse();
        dto.Completed.Should().BeFalse();
    }

    [TestMethod]
    public async Task TicksEachStep()
    {
        _userManager.GetPasskeysAsync(_user).Returns([new UserPasskeyInfo([1], [2], DateTimeOffset.UtcNow, 0, null, false, false, false, [3], [4])]);
        _tokens.GetForUser("u1").Returns([new DevicePushToken { UserId = "u1", Token = "t" }]);
        _user.ProfileImageId = Guid.NewGuid();
        _user.CalendarFeedToken = "feed";
        _user.OnboardingDismissedOn = DateTime.UtcNow;

        var dto = await Get();

        dto.HasPasskey.Should().BeTrue();
        dto.HasPush.Should().BeTrue();
        dto.HasProfilePicture.Should().BeTrue();
        dto.HasCalendarFeed.Should().BeTrue();
        dto.Dismissed.Should().BeTrue();
        dto.Completed.Should().BeTrue();
    }

    [TestMethod]
    public async Task ABrowserSubscription_CountsAsPush()
    {
        _subscriptions.GetForUser("u1").Returns([new PushSubscription { UserId = "u1", Endpoint = "https://push" }]);

        (await Get()).HasPush.Should().BeTrue();
    }

    [TestMethod]
    public async Task UnknownUser_IsNotFound()
    {
        var act = () => Get("nobody");

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task Dismiss_StoresTheTime()
    {
        var users = Substitute.For<IApplicationUserRepository>();
        var now = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(now);

        await new DismissOnboardingHandler(users, time).Handle(new DismissOnboardingCommand("u1"), CancellationToken.None);

        await users.Received(1).SetOnboardingDismissed("u1", now.UtcDateTime);
    }
}
