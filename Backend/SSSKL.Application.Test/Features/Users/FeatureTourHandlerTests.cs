using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Application.Features.Users.Commands.MarkFeatureTourSeen;
using SSSKL.Application.Features.Users.Queries.GetFeatureTourPending;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.Users;

[TestClass]
public class FeatureTourHandlerTests
{
    private UserManager<ApplicationUser> _userManager = null!;
    private IGlobalSettingRepository _settings = null!;
    private ApplicationUser _user = null!;

    [TestInitialize]
    public void Init()
    {
        _userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
        _settings = Substitute.For<IGlobalSettingRepository>();
        _user = new ApplicationUser { Id = "u1", UserName = "lid" };
        _userManager.FindByIdAsync("u1").Returns(_user);
    }

    private async Task<bool> Pending(string id = "u1") =>
        await new GetFeatureTourPendingHandler(_userManager, _settings).Handle(new GetFeatureTourPendingQuery(id), CancellationToken.None);

    private void ResetOn(string value) =>
        _settings.GetByKey(GlobalSettingsKeys.FeatureTourResetOn)
            .Returns(new GlobalSetting { Key = GlobalSettingsKeys.FeatureTourResetOn, Value = value });

    [TestMethod]
    public async Task NeverSeen_IsPending()
    {
        (await Pending()).Should().BeTrue();
    }

    [TestMethod]
    public async Task Seen_WithoutReset_IsNotPending()
    {
        _user.FeatureTourSeenOn = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        (await Pending()).Should().BeFalse();
    }

    [TestMethod]
    public async Task SeenBeforeReset_IsPendingAgain()
    {
        _user.FeatureTourSeenOn = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        ResetOn("2026-12-10T08:00:00.000Z");

        (await Pending()).Should().BeTrue();
    }

    [TestMethod]
    public async Task SeenAfterReset_IsNotPending()
    {
        _user.FeatureTourSeenOn = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
        ResetOn("2026-12-10T08:00:00.000Z");

        (await Pending()).Should().BeFalse();
    }

    [TestMethod]
    public async Task InvalidReset_IsIgnored()
    {
        _user.FeatureTourSeenOn = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        ResetOn("geen datum");

        (await Pending()).Should().BeFalse();
    }

    [TestMethod]
    public async Task UnknownUser_Throws()
    {
        var act = () => Pending("x");

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [TestMethod]
    public async Task MarkSeen_StoresNow()
    {
        var users = Substitute.For<IApplicationUserRepository>();
        var now = new DateTimeOffset(2026, 12, 13, 14, 0, 0, TimeSpan.Zero);
        var handler = new MarkFeatureTourSeenHandler(users, new FakeTimeProvider(now));

        await handler.Handle(new MarkFeatureTourSeenCommand("u1"), CancellationToken.None);

        await users.Received(1).SetFeatureTourSeen("u1", now.UtcDateTime);
    }
}
