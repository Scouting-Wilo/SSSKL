using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ReturnsExtensions;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class QuoteEditViewModelTests
{
    // 11 Nov 2026, 13:30 in Amsterdam (UTC+1).
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 30, 0, TimeSpan.Zero);
    private static readonly Guid QuoteId = Guid.NewGuid();

    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly AppEndpoints _endpoints = new(new Uri("https://api.test"), new Uri("https://web.test"));
    private readonly FakeTimeProvider _time = new(Now);
    private CurrentUserService _currentUser = null!;

    [TestInitialize]
    public void Setup()
    {
        SignIn("me", RoleNames.User);
        _api.GetRolesAsync(Arg.Any<CancellationToken>()).Returns([new RoleItem("1", "Leiding"), new RoleItem("2", "Bevers")]);
        _api.GetGlobalSettingAsync(QuotesViewModel.AllowedRolesSetting, Arg.Any<CancellationToken>()).ReturnsNull();
        _api.GetUsersAsync(0, 1000, Arg.Any<CancellationToken>()).Returns(new Page<UserSummary>
        {
            Items =
            [
                new UserSummary { Id = "me", FullName = "Ik" },
                new UserSummary { Id = "bert", FullName = "Bert", ProfilePictureUrl = "/pic/bert" },
                new UserSummary { Id = "anna", FullName = "Anna" },
            ],
            TotalCount = 3
        });
        _api.CreateQuoteAsync(Arg.Any<QuoteCreate>(), Arg.Any<CancellationToken>()).Returns(new QuoteItem { Id = QuoteId });
    }

    private void SignIn(string id, params string[] roles)
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = id, FullName = "Ik", Roles = roles });
        _currentUser = new CurrentUserService(_api);
    }

    private QuoteEditViewModel Sut(Guid? id = null)
    {
        var sut = new QuoteEditViewModel(_api, _currentUser, _navigator, _dialogs, _endpoints, _time, NullLogger<QuoteEditViewModel>.Instance);
        sut.Initialize(id);
        return sut;
    }

    private static QuoteItem Quote(string createdBy = "me") => new()
    {
        Id = QuoteId, Text = "Wie heeft de taart op?", DateSaid = new DateTime(2026, 11, 2, 23, 0, 0, DateTimeKind.Utc),
        CreatedBy = new UserSummary { Id = createdBy, FullName = "Maker" },
        Authors =
        [
            new QuoteAuthor { ApplicationUserId = "bert", ApplicationUser = new UserSummary { Id = "bert", FullName = "Bert" } },
            new QuoteAuthor { CustomName = "Opa Jan" },
        ],
        VisibleToRoles = ["Stam"],
    };

    [TestMethod]
    public async Task New_StartsToday_WithoutAuthors()
    {
        var sut = Sut();

        await sut.LoadAsync();

        sut.IsNew.Should().BeTrue();
        sut.PageTitle.Should().Be(Texts.NewQuote);
        sut.DateSaid.Should().Be(new DateTime(2026, 11, 11));
        sut.Authors.Should().BeEmpty();
        sut.Roles.Select(r => r.Name).Should().Equal("Leiding", "Bevers");
    }

    [TestMethod]
    public async Task Roles_FollowTheAllowedRolesSetting()
    {
        _api.GetGlobalSettingAsync(QuotesViewModel.AllowedRolesSetting, Arg.Any<CancellationToken>())
            .Returns(new GlobalSetting(QuotesViewModel.AllowedRolesSetting, "Bevers, Stam", ""));
        var sut = Sut();

        await sut.LoadAsync();

        sut.Roles.Select(r => r.Name).Should().Equal("Bevers");
    }

    [TestMethod]
    public async Task AuthorSearch_FindsMembersNotChosenYet_AndTypedNames()
    {
        var sut = Sut();
        await sut.LoadAsync();

        sut.AuthorQuery = "be";
        sut.AuthorMatches.Select(m => m.Name).Should().Equal("Bert");
        sut.AddAuthorCommand.Execute(sut.AuthorMatches[0]);
        sut.AuthorQuery.Should().BeEmpty();

        sut.AuthorQuery = "be";
        sut.AuthorMatches.Should().BeEmpty();

        sut.AuthorQuery = "Opa Jan";
        sut.CanAddTypedAuthor.Should().BeTrue();
        sut.AddTypedAuthorCommand.Execute(null);
        sut.Authors.Select(a => (a.Name, a.IsMember)).Should().Equal(("Bert", true), ("Opa Jan", false));
        sut.HasAuthors.Should().BeTrue();

        sut.RemoveAuthorCommand.Execute(sut.Authors[0]);
        sut.Authors.Select(a => a.Name).Should().Equal("Opa Jan");
    }

    [TestMethod]
    public async Task Save_WithoutTextOrAuthors_Explains()
    {
        var sut = Sut();
        await sut.LoadAsync();

        await sut.SaveCommand.ExecuteAsync(null);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.QuoteTextRequired);

        sut.Text = "Hallo";
        await sut.SaveCommand.ExecuteAsync(null);
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.QuoteAuthorsRequired);
        await _api.DidNotReceiveWithAnyArgs().CreateQuoteAsync(default!, default);
    }

    [TestMethod]
    public async Task SaveNew_PostsTheQuote_AndOpensIt()
    {
        var sut = Sut();
        await sut.LoadAsync();
        sut.Text = "  Wie heeft de taart op?  ";
        sut.AuthorQuery = "bert";
        sut.AddAuthorCommand.Execute(sut.AuthorMatches[0]);
        sut.AuthorQuery = "Opa Jan";
        sut.AddTypedAuthorCommand.Execute(null);
        sut.Roles[1].IsSelected = true;
        sut.SendNotification = true;

        await sut.SaveCommand.ExecuteAsync(null);

        await _api.Received(1).CreateQuoteAsync(Arg.Is<QuoteCreate>(q =>
            q.Text == "Wie heeft de taart op?" &&
            q.DateSaid == new DateTime(2026, 11, 10, 23, 0, 0, DateTimeKind.Utc) &&
            q.Authors.Count == 2 && q.Authors[0].ApplicationUserId == "bert" && q.Authors[0].CustomName == null &&
            q.Authors[1].ApplicationUserId == null && q.Authors[1].CustomName == "Opa Jan" &&
            q.VisibleToRoles.SequenceEqual(new[] { "Bevers" }) && q.SendNotification), Arg.Any<CancellationToken>());
        await _navigator.Received(1).CloseAsync();
        await _navigator.Received(1).OpenAsync($"quotes/{QuoteId}");
    }

    [TestMethod]
    public async Task Edit_FillsTheForm_AndKeepsRolesThatAreNotOffered()
    {
        _api.GetQuoteAsync(QuoteId, Arg.Any<CancellationToken>()).Returns(Quote());
        var sut = Sut(QuoteId);

        await sut.LoadAsync();

        sut.PageTitle.Should().Be(Texts.EditQuote);
        sut.Text.Should().Be("Wie heeft de taart op?");
        sut.DateSaid.Should().Be(new DateTime(2026, 11, 3));
        sut.Authors.Select(a => a.Name).Should().Equal("Bert", "Opa Jan");
        sut.Roles.Where(r => r.IsSelected).Select(r => r.Name).Should().Equal("Stam");

        await sut.SaveCommand.ExecuteAsync(null);

        await _api.Received(1).UpdateQuoteAsync(QuoteId, Arg.Is<QuoteSave>(q =>
            q.DateSaid == new DateTime(2026, 11, 2, 23, 0, 0, DateTimeKind.Utc) && q.VisibleToRoles.SequenceEqual(new[] { "Stam" })),
            Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync(Texts.QuoteSaved);
        await _navigator.Received(1).CloseAsync();
    }

    [TestMethod]
    public async Task Edit_SomeoneElsesQuote_ClosesTheForm()
    {
        var quote = Quote(createdBy: "other") with { Authors = [new QuoteAuthor { CustomName = "Opa Jan" }] };
        _api.GetQuoteAsync(QuoteId, Arg.Any<CancellationToken>()).Returns(quote);
        var sut = Sut(QuoteId);

        await sut.LoadAsync();

        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.EditQuoteNotAllowed);
        await _navigator.Received(1).CloseAsync();
        sut.HasLoaded.Should().BeFalse();
    }

    [TestMethod]
    public async Task Save_Refused_ShowsTheApiMessage()
    {
        _api.CreateQuoteAsync(Arg.Any<QuoteCreate>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(HttpStatusCode.BadRequest, "Te lang"));
        var sut = Sut();
        await sut.LoadAsync();
        sut.Text = "Hallo";
        sut.AuthorQuery = "Opa";
        sut.AddTypedAuthorCommand.Execute(null);

        await sut.SaveCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.Error, "Te lang");
        sut.IsSaving.Should().BeFalse();
    }
}
