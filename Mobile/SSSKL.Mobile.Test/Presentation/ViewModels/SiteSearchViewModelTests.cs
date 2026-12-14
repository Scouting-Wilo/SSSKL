using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Navigation;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class SiteSearchViewModelTests
{
    private static readonly Guid EventId = Guid.NewGuid();
    private static readonly Guid QuoteId = Guid.NewGuid();
    private static readonly Guid ProductId = Guid.NewGuid();

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    private static readonly SearchResults Results = new()
    {
        Query = "jan",
        Members = [new SearchMember("u1", "jan", "Jan J", "/api/v1/blob/profilepicture/image/1")],
        Events = [new SearchEvent(EventId, "Jantjes feest", new DateTime(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc), new DateTime(2027, 1, 1, 20, 0, 0, DateTimeKind.Utc), "Clubhuis")],
        Quotes = [new SearchQuote(QuoteId, "Jan zei iets", new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc))],
        Products = [new SearchProduct(ProductId, "Jandrink", 1.25m)],
    };

    private SiteSearchViewModel CreateSut(bool isAdmin = false)
    {
        var sut = new SiteSearchViewModel(_api, _navigator, _time, NullLogger<SiteSearchViewModel>.Instance);
        var roles = isAdmin ? new[] { RoleNames.Admin } : new[] { RoleNames.User };
        sut.SetMenu(MoreMenu.Build(new CurrentUser { Id = "me", Roles = roles }, canAccessQuotes: true), isAdmin);
        return sut;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(5);
        }
        condition().Should().BeTrue();
    }

    [TestMethod]
    public async Task Typing_SearchesOnceAfterTheDelay_AndGroupsTheResults()
    {
        _api.SearchAsync("jan", SiteSearchViewModel.Take, Arg.Any<CancellationToken>()).Returns(Results);
        var sut = CreateSut();

        sut.Query = "j";
        sut.Query = "ja";
        sut.Query = "jan";
        sut.IsActive.Should().BeTrue();
        await _api.DidNotReceiveWithAnyArgs().SearchAsync(default!, default, default);

        _time.Advance(SiteSearchViewModel.SearchDelay);
        await WaitUntilAsync(() => sut.Groups.Count >= 4);

        await _api.ReceivedWithAnyArgs(1).SearchAsync(default!, default, default);
        sut.Groups.Select(g => g.Title).Should().Equal(
            Texts.SiteSearchGroupMembers, Texts.SiteSearchGroupEvents, Texts.SiteSearchGroupQuotes, Texts.SiteSearchGroupProducts);
        var member = sut.Groups[0].Hits.Single();
        member.Path.Should().Be(NativeRoutes.UserProfilePath("u1"));
        member.Detail.Should().Be("jan");
        member.IsFirst.Should().BeTrue();
        sut.Groups[1].Hits.Single().Detail.Should().Contain("Clubhuis");
        sut.Groups[3].Hits.Single().Detail.Should().Contain("1,25");
        sut.IsSearching.Should().BeFalse();
        sut.Message.Should().BeNull();
    }

    [TestMethod]
    public async Task Hits_OpenTheirSpaPath_SoNativeRoutesPicksTheNativePage()
    {
        _api.SearchAsync("jan", Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(Results);
        var sut = CreateSut();
        sut.Query = "jan";
        _time.Advance(SiteSearchViewModel.SearchDelay);
        await WaitUntilAsync(() => sut.Groups.Count >= 4);

        foreach (var hit in sut.Groups.SelectMany(g => g.Hits))
        {
            await sut.OpenCommand.ExecuteAsync(hit);
        }

        Received.InOrder(() =>
        {
            _navigator.OpenAsync("users/u1");
            _navigator.OpenAsync($"events/{EventId}");
            _navigator.OpenAsync($"quotes/{QuoteId}");
            _navigator.OpenAsync("pos");
        });
        NativeRoutes.Resolve($"events/{EventId}").Should().NotBeNull();
        NativeRoutes.Resolve($"quotes/{QuoteId}").Should().NotBeNull();
    }

    [TestMethod]
    public async Task Products_OpenTheAdminPage_ForAdmins()
    {
        _api.SearchAsync("jan", Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(Results);
        var sut = CreateSut(isAdmin: true);
        sut.Query = "jan";
        _time.Advance(SiteSearchViewModel.SearchDelay);
        await WaitUntilAsync(() => sut.Groups.Count >= 4);

        sut.Groups.Last().Hits.Single().Path.Should().Be("admin/products");
    }

    [TestMethod]
    public void MenuEntries_MatchAtOnce_WithoutTheApi_AndAdminPagesOnlyForAdmins()
    {
        var sut = CreateSut();
        sut.Query = "inst";

        var pages = sut.Groups.Single();
        pages.Title.Should().Be(Texts.SiteSearchGroupPages);
        pages.Hits.Select(h => h.Path).Should().Contain("settings");
        sut.Message.Should().BeNull();
        _api.DidNotReceiveWithAnyArgs().SearchAsync(default!, default, default);

        sut.Query = "gebruikers";
        sut.Groups.Should().BeEmpty();

        var admin = CreateSut(isAdmin: true);
        admin.Query = "gebruikers";
        admin.Groups.Single().Hits.Select(h => h.Path).Should().Contain("admin/users");
    }

    [TestMethod]
    public async Task NothingFound_SaysSo()
    {
        _api.SearchAsync("zzz", Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new SearchResults { Query = "zzz" });
        var sut = CreateSut();

        sut.Query = "zzz";
        sut.Message.Should().BeNull("the API hasn't answered yet");
        _time.Advance(SiteSearchViewModel.SearchDelay);

        await WaitUntilAsync(() => sut.Message is not null);
        sut.Message.Should().Be(Texts.SiteSearchNoResults("zzz"));
        sut.HasMessage.Should().BeTrue();
    }

    [TestMethod]
    public async Task Failure_SaysSearchFailed()
    {
        _api.SearchAsync("zzz", Arg.Any<int>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();

        sut.Query = "zzz";
        _time.Advance(SiteSearchViewModel.SearchDelay);

        await WaitUntilAsync(() => sut.Message is not null);
        sut.Message.Should().Be(Texts.SiteSearchFailed);
        sut.IsSearching.Should().BeFalse();
    }

    [TestMethod]
    public void ShortQueryWithoutMenuMatch_ShowsTheHint_AndClearResets()
    {
        var sut = CreateSut();

        sut.Query = "x";
        sut.Message.Should().Be(Texts.SiteSearchHint);

        sut.ClearCommand.Execute(null);
        sut.Query.Should().BeEmpty();
        sut.IsInactive.Should().BeTrue();
        sut.Message.Should().BeNull();
        sut.Groups.Should().BeEmpty();
    }

    [TestMethod]
    public void Normalize_IgnoresCaseAndAccents()
    {
        SiteSearchViewModel.Normalize("  Café ÉÉN ").Should().Be("cafe een");
    }
}
