using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.Quotes;
using SSSKL.Application.Features.Search;
using SSSKL.Application.Features.Search.Queries.Search;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Application.Test.Util;

namespace SSSKL.Application.Test.Features.Search;

[TestClass]
public class SearchHandlerTests
{
    private const string UserId = "user-1";

    private IApplicationUserRepository _users = null!;
    private IEventRepository _events = null!;
    private IQuoteRepository _quotes = null!;
    private IProductRepository _products = null!;
    private IUserRoleProvider _roleProvider = null!;
    private IGlobalSettingRepository _settings = null!;
    private readonly TestFeatureSwitches _features = new();
    private SearchHandler _sut = null!;

    [TestInitialize]
    public void Init()
    {
        _users = Substitute.For<IApplicationUserRepository>();
        _events = Substitute.For<IEventRepository>();
        _quotes = Substitute.For<IQuoteRepository>();
        _products = Substitute.For<IProductRepository>();
        _roleProvider = Substitute.For<IUserRoleProvider>();
        _settings = Substitute.For<IGlobalSettingRepository>();
        _roleProvider.GetRoles(UserId).Returns(new List<string> { Roles.User, "Leiding" });

        _users.Search(default!, default).ReturnsForAnyArgs(new List<ApplicationUser>());
        _events.Search(default!, default, default, default).ReturnsForAnyArgs(new List<Event>());
        _quotes.Search(default!, default, default, default).ReturnsForAnyArgs(new List<Quote>());
        _products.Search(default!, default, default).ReturnsForAnyArgs(new List<Product>());

        _sut = new SearchHandler(_users, _events, _quotes, _products, _roleProvider, new QuoteAccess(_settings, _roleProvider), _features);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" a ")]
    public async Task ShortQuery_ReturnsEmptyGroupsWithoutQuerying(string? query)
    {
        var result = await _sut.Handle(new SearchQuery(query, 5, UserId), CancellationToken.None);

        result.Members.Should().BeEmpty();
        result.Events.Should().BeEmpty();
        result.Quotes.Should().BeEmpty();
        result.Products.Should().BeEmpty();
        await _users.DidNotReceiveWithAnyArgs().Search(default!, default);
        await _events.DidNotReceiveWithAnyArgs().Search(default!, default, default, default);
    }

    [TestMethod]
    public async Task MapsEveryGroup_AndNeverExposesSaldo()
    {
        var imageId = Guid.NewGuid();
        _users.Search("jan", 5).Returns(new List<ApplicationUser>
        {
            new() { Id = "u2", UserName = "jan", Name = "Jan", Surname = "Jansen", Saldo = 42m, ProfileImageId = imageId }
        });
        var start = new DateTime(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);
        _events.Search("jan", 5, Arg.Any<IList<string>?>(), false).Returns(new List<Event>
        {
            new() { Id = Guid.NewGuid(), Title = "Jantje's feest", StartDateTime = start, EndDateTime = start.AddHours(3), LocationName = "Clubhuis" }
        });
        _quotes.Search("jan", 5, Arg.Any<IList<string>?>(), false).Returns(new List<Quote> { new() { Id = Guid.NewGuid(), Text = "Jan zei iets" } });
        _products.Search("jan", 5, true).Returns(new List<Product> { new() { Id = Guid.NewGuid(), Name = "Jandrink", Price = 1.25m } });

        var result = await _sut.Handle(new SearchQuery("  jan ", 5, UserId), CancellationToken.None);

        result.Query.Should().Be("jan");
        var member = result.Members.Should().ContainSingle().Subject;
        member.FullName.Should().Be("Jan J");
        member.ProfilePictureUrl.Should().Be($"/api/v1/blob/profilepicture/image/{imageId}");
        typeof(SSSKL.Contracts.Dto.Api.v1.SearchMemberDto).GetProperties().Select(p => p.Name).Should().NotContain("Saldo");
        result.Events.Should().ContainSingle().Which.LocationName.Should().Be("Clubhuis");
        result.Quotes.Should().ContainSingle().Which.Snippet.Should().Be("Jan zei iets");
        result.Products.Should().ContainSingle().Which.Price.Should().Be(1.25m);
    }

    [TestMethod]
    public async Task PassesTheUsersRolesForEventAndQuoteVisibility()
    {
        await _sut.Handle(new SearchQuery("feest", 5, UserId), CancellationToken.None);

        await _events.Received(1).Search("feest", 5,
            Arg.Is<IList<string>?>(r => r != null && r.Contains("Leiding")), false);
        await _quotes.Received(1).Search("feest", 5,
            Arg.Is<IList<string>?>(r => r != null && r.Contains("Leiding")), false);
        // Members only see what the POS offers.
        await _products.Received(1).Search("feest", 5, true);
    }

    [TestMethod]
    public async Task Admin_SeesEverything()
    {
        _roleProvider.GetRoles(UserId).Returns(new List<string> { Roles.Admin });

        await _sut.Handle(new SearchQuery("feest", 5, UserId), CancellationToken.None);

        await _events.Received(1).Search("feest", 5, Arg.Any<IList<string>?>(), true);
        await _quotes.Received(1).Search("feest", 5, Arg.Any<IList<string>?>(), true);
        await _products.Received(1).Search("feest", 5, false);
    }

    [TestMethod]
    public async Task QuotesFeatureRestricted_UserWithoutRole_GetsNoQuotes()
    {
        _settings.GetByKey("QuotesFeatureAllowedRoles").Returns(new GlobalSetting { Key = "QuotesFeatureAllowedRoles", Value = "Bestuur" });

        var result = await _sut.Handle(new SearchQuery("feest", 5, UserId), CancellationToken.None);

        result.Quotes.Should().BeEmpty();
        await _quotes.DidNotReceiveWithAnyArgs().Search(default!, default, default, default);
        await _events.ReceivedWithAnyArgs(1).Search(default!, default, default, default);
    }

    [TestMethod]
    public async Task QuotesFeatureRestricted_UserWithRole_GetsQuotes()
    {
        _settings.GetByKey("QuotesFeatureAllowedRoles").Returns(new GlobalSetting { Key = "QuotesFeatureAllowedRoles", Value = "Leiding" });

        await _sut.Handle(new SearchQuery("feest", 5, UserId), CancellationToken.None);

        await _quotes.ReceivedWithAnyArgs(1).Search(default!, default, default, default);
    }

    [TestMethod]
    [DataRow(0, SearchHandler.DefaultTake)]
    [DataRow(-3, SearchHandler.DefaultTake)]
    [DataRow(3, 3)]
    [DataRow(500, SearchHandler.MaxTake)]
    public async Task ClampsTake(int take, int expected)
    {
        await _sut.Handle(new SearchQuery("feest", take, UserId), CancellationToken.None);

        await _users.Received(1).Search("feest", expected);
    }

    [TestMethod]
    public async Task LongQuery_IsCut()
    {
        await _sut.Handle(new SearchQuery(new string('x', 300), 5, UserId), CancellationToken.None);

        await _users.Received(1).Search(new string('x', SearchHandler.MaxQueryLength), 5);
    }

    [TestMethod]
    public void Snippet_ShortText_IsKeptOnOneLine()
    {
        SearchMappings.Snippet("Hallo\n  wereld", "wereld").Should().Be("Hallo wereld");
    }

    [TestMethod]
    public void Snippet_LongText_IsCutAroundTheMatch()
    {
        var text = string.Join(' ', Enumerable.Repeat("woord", 40)) + " BIJZONDER " + string.Join(' ', Enumerable.Repeat("eind", 40));

        var snippet = SearchMappings.Snippet(text, "bijzonder", 60);

        snippet.Should().StartWith("…").And.EndWith("…").And.Contain("BIJZONDER");
        snippet.Trim('…').Length.Should().BeLessThanOrEqualTo(60);
    }

    [TestMethod]
    public void Snippet_LongTextMatchNearStart_StartsAtTheBeginning()
    {
        var text = "Begin " + new string('a', 200);

        var snippet = SearchMappings.Snippet(text, "begin", 50);

        snippet.Should().StartWith("Begin").And.EndWith("…");
    }

    [TestMethod]
    public async Task SwitchedOffEventsAndQuotes_FindNothing()
    {
        _features.Disabled.UnionWith([AppFeatures.Events, AppFeatures.Quotes]);

        var result = await _sut.Handle(new SearchQuery("feest", 5, UserId), CancellationToken.None);

        result.Events.Should().BeEmpty();
        result.Quotes.Should().BeEmpty();
        await _events.DidNotReceiveWithAnyArgs().Search(default!, default, default, default);
        await _quotes.DidNotReceiveWithAnyArgs().Search(default!, default, default, default);
        await _users.Received(1).Search("feest", 5);
    }
}
