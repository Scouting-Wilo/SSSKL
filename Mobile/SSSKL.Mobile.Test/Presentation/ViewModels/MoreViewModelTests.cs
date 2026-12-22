using SSSKL.Mobile.Core.Navigation;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using NSubstitute;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class MoreViewModelTests
{
    public TestContext TestContext { get; set; } = null!;

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private CurrentUserService _currentUser = null!;

    private static readonly CurrentUser Jan = new()
    {
        Id = "u1", UserName = "jan", FullName = "Jan Jansen", Saldo = -2.5m, Roles = [RoleNames.User],
        ProfilePictureUrl = "/api/v1/blob/jan.png"
    };

    [TestInitialize]
    public void Setup()
    {
        _currentUser = new CurrentUserService(_api);
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(Jan);
        _api.CanAccessQuotesAsync(Arg.Any<CancellationToken>()).Returns(true);
    }

    private static readonly AppEndpoints Endpoints = new(new Uri("https://api.test"), new Uri("https://web.test"));

    private MoreViewModel CreateSut() => new(
        _api, _currentUser, _navigator, _dialogs, Endpoints,
        new SiteSearchViewModel(_api, _navigator, TimeProvider.System, NullLogger<SiteSearchViewModel>.Instance),
        NullLogger<MoreViewModel>.Instance);

    [TestMethod]
    public async Task LoadAsync_ShowsUserAndMenu()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.DisplayName.Should().Be("Jan Jansen");
        sut.Initials.Should().Be("JJ");
        sut.PictureUrl.Should().Be("https://api.test/api/v1/blob/jan.png");
        sut.HasPicture.Should().BeTrue();
        sut.IsSaldoNegative.Should().BeTrue();
        sut.Saldo.Should().Contain("2,50");
        sut.Sections.SelectMany(s => s.Entries).Should().NotContain(e => e.Path == "notifications", "Notificaties is on the Profiel tab");
        sut.Sections.SelectMany(s => s.Entries).Should().NotContain(e => e.Path == "orders/saldo", "Mijn saldo is the Saldo tab");
        sut.Sections.SelectMany(s => s.Entries).Should().Contain(e => e.Path == "quotes");
    }

    [TestMethod]
    public async Task LoadAsync_GivesTheSearchBarTheMenu()
    {
        // Arrange
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);

        // Act
        sut.Search.Query = "Vinger";

        // Assert
        sut.Search.Groups.Single().Hits.Select(h => h.Path).Should().Equal(NativeRoutes.ChooserPath);
    }

    [TestMethod]
    public async Task LoadAsync_ProbesFail_StillShowsTheMenu()
    {
        // Arrange
        _api.CanAccessQuotesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert: like the SPA, quotes stay visible when the probe fails.
        sut.Sections.SelectMany(s => s.Entries).Should().Contain(e => e.Path == "quotes");
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    [DataRow(true, false, true)]
    [DataRow(true, true, false)]
    [DataRow(false, false, false)]
    public async Task LoadAsync_ListsTheJaaroverzichtWhileMembersCanOpenIt(bool available, bool preview, bool listed)
    {
        // Arrange
        _api.GetYearInReviewStatusAsync(Arg.Any<CancellationToken>())
            .Returns(new YearInReviewStatus { Available = available, IsPreview = preview, Year = 2026 });
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        var entry = sut.Sections.SelectMany(s => s.Entries).FirstOrDefault(e => e.Path == MoreMenu.YearInReviewPath);
        (entry is not null).Should().Be(listed);
        if (listed) entry!.Title.Should().Be("Jaaroverzicht 2026");
    }

    [TestMethod]
    public async Task LoadAsync_JaaroverzichtStatusFails_StillShowsTheMenu()
    {
        // Arrange
        _api.GetYearInReviewStatusAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.Sections.SelectMany(s => s.Entries).Should().NotContain(e => e.Path == MoreMenu.YearInReviewPath);
        sut.Sections.SelectMany(s => s.Entries).Should().Contain(e => e.Path == "quotes");
    }

    [TestMethod]
    public async Task LoadAsync_KnownKiosk_DoesNotAskForTheJaaroverzicht()
    {
        // Arrange: the account is known from an earlier load.
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(Jan with { Roles = [RoleNames.Kiosk] });
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.ClearReceivedCalls();
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        await _api.DidNotReceive().GetYearInReviewStatusAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LoadAsync_UserFailsWithoutCache_ShowsAnError()
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();
        sut.IsRefreshing = true;

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.LoadFailed);
        sut.Sections.Should().BeEmpty();
        sut.IsRefreshing.Should().BeFalse();
    }

    [TestMethod]
    public async Task LoadAsync_UserFailsWithCache_KeepsTheCachedUser()
    {
        // Arrange
        await _currentUser.RefreshAsync(TestContext.CancellationToken);
        _api.GetMeAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.DisplayName.Should().Be("Jan Jansen");
        sut.Sections.Should().NotBeEmpty();
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
    }

    [TestMethod]
    public async Task LoadAsync_Unchanged_KeepsTheSameSectionObjects()
    {
        // Arrange
        var sut = CreateSut();
        await sut.LoadCommand.ExecuteAsync(null);
        var first = sut.Sections[0];

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert: no flicker on revisits.
        sut.Sections[0].Should().BeSameAs(first);
    }

    [TestMethod]
    [DataRow("events")]
    [DataRow("settings")]
    public async Task OpenCommand_HandsTheRouteToTheNavigator(string path)
    {
        // Act
        await CreateSut().OpenCommand.ExecuteAsync(new MenuEntry("x", Icons.Calendar, path));

        // Assert: the navigator decides native vs. WebView (NativeRoutes).
        await _navigator.Received(1).OpenAsync(path);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LoadAsync_ShowsTheSecondFactorBannerOnlyWhenRequired(bool required)
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>())
            .Returns(Jan with { Roles = [RoleNames.Admin], SecondFactorRequired = required });
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.SecondFactorRequired.Should().Be(required);
    }

    [TestMethod]
    public async Task LoadAsync_PendingAccount_ShowsTheBannerAndOnlyTheChooser()
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>())
            .Returns(Jan with { Roles = [RoleNames.Guest], MembershipPending = true });
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.MembershipPending.Should().BeTrue();
        sut.Sections.SelectMany(s => s.Entries).Select(e => e.Path).Should().Equal(NativeRoutes.ChooserPath);
    }

    [TestMethod]
    public async Task OpenSecuritySettingsCommand_OpensTheSecurityTab()
    {
        // Act
        await CreateSut().OpenSecuritySettingsCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(1).OpenAsync(SettingsViewModel.SecurityPath);
    }

    [TestMethod]
    public async Task OpenProfileCommand_SwitchesToTheProfileTab()
    {
        // Act
        await CreateSut().OpenProfileCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(1).OpenProfileAsync();
    }

    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 0)]
    public async Task LogoutCommand_SignsOutOnlyWhenConfirmed(bool confirmed, int signOuts)
    {
        // Arrange
        _dialogs.ConfirmAsync(Texts.Logout, Texts.ConfirmLogout, Texts.Logout, Texts.Cancel).Returns(confirmed);

        // Act
        await CreateSut().LogoutCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(signOuts).SignOutAsync();
    }
}
