using AwesomeAssertions;
using NSubstitute;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Test.Core.Services;

[TestClass]
public class CurrentUserServiceFeatureTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void SignedOut_EverythingIsOn()
    {
        var sut = new CurrentUserService(_api);

        sut.IsFeatureEnabled(AppFeatures.Quotes).Should().BeTrue();
        sut.ShowsEvents.Should().BeTrue();
    }

    [TestMethod]
    public async Task EventsSwitchedOff_HidesTheTabAndTellsItChanged()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", DisabledFeatures = ["EVENTS"] });
        var sut = new CurrentUserService(_api);
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await sut.RefreshAsync(TestContext.CancellationToken);

        sut.ShowsEvents.Should().BeFalse();
        sut.IsFeatureEnabled(AppFeatures.Events).Should().BeFalse("names are matched without case");
        sut.IsFeatureEnabled(AppFeatures.Quotes).Should().BeTrue();
        changed.Should().Contain(nameof(CurrentUserService.ShowsEvents));
    }

    [TestMethod]
    public async Task Pending_NoEventsTab()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", MembershipPending = true });
        var sut = new CurrentUserService(_api);

        await sut.RefreshAsync(TestContext.CancellationToken);

        sut.ShowsEvents.Should().BeFalse();
        sut.ShowsSaldo.Should().BeFalse();
    }

    [TestMethod]
    public async Task Member_SaldoTab()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me" });
        var sut = new CurrentUserService(_api);
        var changed = new List<string?>();
        sut.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await sut.RefreshAsync(TestContext.CancellationToken);

        sut.ShowsSaldo.Should().BeTrue();
        changed.Should().Contain(nameof(CurrentUserService.ShowsSaldo));
    }
}
