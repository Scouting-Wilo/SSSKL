using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class ProductWishesViewModelTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IHaptics _haptics = Substitute.For<IHaptics>();
    private CurrentUserService _currentUser = null!;

    private static ProductWishItem Wish(string name, int votes, int day, bool voted = false, bool canDelete = false, string status = ProductWishStatus.Open) => new()
    {
        Id = Guid.NewGuid(), Name = name, VoteCount = votes, HasVoted = voted, CanDelete = canDelete, Status = status,
        CreatedByName = "Anna S", CreatedOn = new DateTime(2026, 12, day, 12, 0, 0, DateTimeKind.Utc),
    };

    private readonly ProductWishItem _mate = Wish("Club-Mate", 5, 1);
    private readonly ProductWishItem _tonic = Wish("Tonic", 2, 2, voted: true, canDelete: true);

    [TestInitialize]
    public async Task Setup()
    {
        _currentUser = new CurrentUserService(_api);
        await SetUserAsync(readOnly: false);
        _api.GetProductWishesAsync(ProductWishStatus.Open, Arg.Any<CancellationToken>())
            .Returns(new ProductWishList { Items = [_tonic, _mate], CanManage = false });
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(true);
    }

    private async Task SetUserAsync(bool readOnly)
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Ik", ReadOnly = readOnly });
        await _currentUser.RefreshAsync();
    }

    private async Task<ProductWishesViewModel> LoadedAsync()
    {
        var sut = new ProductWishesViewModel(_api, _currentUser, _dialogs, _haptics, NullLogger<ProductWishesViewModel>.Instance);
        await sut.LoadCommand.ExecuteAsync(null);
        return sut;
    }

    [TestMethod]
    public async Task Load_RanksByVotes()
    {
        var sut = await LoadedAsync();

        sut.Wishes.Select(w => w.Name).Should().Equal("Club-Mate", "Tonic");
        sut.Wishes[0].RankText.Should().Be("1");
        sut.Wishes[0].IsTop.Should().BeTrue();
        sut.Wishes[0].Meta.Should().StartWith("Door Anna S · ");
        sut.Wishes[1].HasVoted.Should().BeTrue();
        sut.Wishes[1].HasActions.Should().BeTrue();
        sut.Wishes[0].HasActions.Should().BeFalse();
        sut.IsEmpty.Should().BeFalse();
    }

    [TestMethod]
    public void Rank_TiesGoToTheOldest()
    {
        var older = Wish("Oud", 3, 1);
        var newer = Wish("Nieuw", 3, 5);
        ProductWishesViewModel.Rank([newer, older, Wish("Top", 9, 9)]).Select(w => w.Name).Should().Equal("Top", "Oud", "Nieuw");
    }

    [TestMethod]
    public async Task ToggleVote_ReRanks()
    {
        _api.ToggleProductWishVoteAsync(_tonic.Id, Arg.Any<CancellationToken>()).Returns(_tonic with { VoteCount = 8, HasVoted = true });
        var sut = await LoadedAsync();

        await sut.ToggleVoteCommand.ExecuteAsync(sut.Wishes[1]);

        sut.Wishes[0].Name.Should().Be("Tonic");
        sut.Wishes[0].VotesText.Should().Be("8");
    }

    [TestMethod]
    public async Task Add_PutsTheNewWishInTheList_AndClearsTheForm()
    {
        _api.CreateProductWishAsync(Arg.Any<ProductWishCreate>(), Arg.Any<CancellationToken>())
            .Returns(ci => Wish(ci.Arg<ProductWishCreate>().Name, 1, 3, voted: true, canDelete: true));
        var sut = await LoadedAsync();
        sut.NewName = "  Cola zero ";
        sut.NewNote = " ";

        sut.AddCommand.CanExecute(null).Should().BeTrue();
        await sut.AddCommand.ExecuteAsync(null);

        await _api.Received(1).CreateProductWishAsync(Arg.Is<ProductWishCreate>(c => c.Name == "Cola zero" && c.Note == null), Arg.Any<CancellationToken>());
        sut.Wishes.Select(w => w.Name).Should().Contain("Cola zero");
        sut.NewName.Should().BeEmpty();
    }

    [TestMethod]
    public async Task Add_Conflict_ShowsTheApiMessage()
    {
        _api.CreateProductWishAsync(Arg.Any<ProductWishCreate>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(HttpStatusCode.Conflict, "Deze wens staat er al: stem erop."));
        var sut = await LoadedAsync();
        sut.NewName = "Club-Mate";

        await sut.AddCommand.ExecuteAsync(null);

        await _dialogs.Received(1).AlertAsync(Texts.ProductWishAddFailed, "Deze wens staat er al: stem erop.");
    }

    [TestMethod]
    public async Task Add_IsOffWithoutAName() =>
        (await LoadedAsync()).AddCommand.CanExecute(null).Should().BeFalse();

    [TestMethod]
    public async Task Actions_Delete_RemovesTheWish()
    {
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.Delete);
        var sut = await LoadedAsync();

        await sut.ShowActionsCommand.ExecuteAsync(sut.Wishes[1]);

        await _api.Received(1).DeleteProductWishAsync(_tonic.Id, Arg.Any<CancellationToken>());
        sut.Wishes.Should().ContainSingle(w => w.Name == "Club-Mate");
    }

    [TestMethod]
    public async Task Actions_AdminMarksAdded_TheWishLeavesTheOpenList()
    {
        _api.GetProductWishesAsync(ProductWishStatus.Open, Arg.Any<CancellationToken>())
            .Returns(new ProductWishList { Items = [_mate], CanManage = true });
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>()).Returns(Texts.ProductWishMarkAdded);
        var sut = await LoadedAsync();
        sut.Wishes[0].HasActions.Should().BeTrue();

        await sut.ShowActionsCommand.ExecuteAsync(sut.Wishes[0]);

        await _api.Received(1).SetProductWishStatusAsync(_mate.Id, ProductWishStatus.Added, Arg.Any<CancellationToken>());
        sut.Wishes.Should().BeEmpty();
        sut.IsEmpty.Should().BeTrue();
    }

    [TestMethod]
    public async Task Filter_LoadsTheOtherList()
    {
        _api.GetProductWishesAsync(ProductWishStatus.Declined, Arg.Any<CancellationToken>())
            .Returns(new ProductWishList { Items = [Wish("Absint", 1, 1, status: ProductWishStatus.Declined)] });
        var sut = await LoadedAsync();

        await sut.SetStatusFilterCommand.ExecuteAsync(ProductWishStatus.Declined);

        sut.Wishes.Should().ContainSingle();
        sut.Wishes[0].ShowsRank.Should().BeFalse();
        sut.Wishes[0].CanVote.Should().BeFalse();
        sut.EmptyTitle.Should().Be(Texts.ProductWishesEmptyDeclined);
    }

    [TestMethod]
    public async Task ReviewAccount_CannotAddOrVote()
    {
        await SetUserAsync(readOnly: true);
        var sut = await LoadedAsync();

        sut.CanAdd.Should().BeFalse();
        sut.Wishes.Should().OnlyContain(w => !w.CanVote);
        await sut.ToggleVoteCommand.ExecuteAsync(sut.Wishes[0]);
        await _api.DidNotReceiveWithAnyArgs().ToggleProductWishVoteAsync(default);
    }

    [TestMethod]
    public async Task Load_Failure_ShowsTheErrorState()
    {
        _api.GetProductWishesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = await LoadedAsync();
        sut.HasLoadError.Should().BeTrue();
    }

    [TestMethod]
    public async Task Row_ShowsTheNoteAndADescriptionForScreenReaders()
    {
        var row = new ProductWishRow(_tonic with { Note = "Voor bij de gin" }, 4, "meta", true, true, true);
        row.HasNote.Should().BeTrue();
        row.Note.Should().Be("Voor bij de gin");
        row.IsTop.Should().BeFalse();
        row.VoteIcon.Should().Be(Icons.ThumbUp);
        row.Description.Should().Contain("Tonic").And.Contain("2");
        new ProductWishRow(_mate with { Note = " " }, 1, "meta", true, true, false).HasNote.Should().BeFalse();
        (await LoadedAsync()).ShowSkeleton.Should().BeFalse();
    }

    [TestMethod]
    public async Task Add_TooLongName_IsRefusedAndALongNoteIsCut()
    {
        _api.CreateProductWishAsync(Arg.Any<ProductWishCreate>(), Arg.Any<CancellationToken>())
            .Returns(ci => Wish(ci.Arg<ProductWishCreate>().Name, 1, 3));
        var sut = await LoadedAsync();
        sut.NewName = new string('x', ProductWishesViewModel.MaxNameLength + 1);

        await sut.AddCommand.ExecuteAsync(null);

        await _api.DidNotReceiveWithAnyArgs().CreateProductWishAsync(default!);
        sut.NewName = "Ginger beer";
        sut.NewNote = new string('n', ProductWishesViewModel.MaxNoteLength + 20);
        await sut.AddCommand.ExecuteAsync(null);
        await _api.Received(1).CreateProductWishAsync(
            Arg.Is<ProductWishCreate>(c => c.Note!.Length == ProductWishesViewModel.MaxNoteLength), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Add_FromAnotherFilter_GoesBackToTheOpenList()
    {
        _api.GetProductWishesAsync(ProductWishStatus.Added, Arg.Any<CancellationToken>()).Returns(new ProductWishList());
        _api.CreateProductWishAsync(Arg.Any<ProductWishCreate>(), Arg.Any<CancellationToken>()).Returns(Wish("Cola", 1, 3));
        var sut = await LoadedAsync();
        await sut.SetStatusFilterCommand.ExecuteAsync(ProductWishStatus.Added);
        sut.EmptyTitle.Should().Be(Texts.ProductWishesEmptyAdded);
        sut.NewName = "Cola";

        await sut.AddCommand.ExecuteAsync(null);

        sut.Status.Should().Be(ProductWishStatus.Open);
        sut.EmptyTitle.Should().Be(Texts.ProductWishesEmpty);
        await _api.Received(2).GetProductWishesAsync(ProductWishStatus.Open, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task ToggleVote_Fails_ShowsAToast()
    {
        _api.ToggleProductWishVoteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = await LoadedAsync();

        await sut.ToggleVoteCommand.ExecuteAsync(sut.Wishes[0]);

        await _dialogs.Received(1).ToastAsync(Texts.ProductWishActionFailed);
        _haptics.Received(1).Error();
    }

    [TestMethod]
    public async Task Actions_NotForOthersWishes_AndFailuresShowAToast()
    {
        _api.GetProductWishesAsync(ProductWishStatus.Open, Arg.Any<CancellationToken>())
            .Returns(new ProductWishList { Items = [_tonic], CanManage = true });
        _api.SetProductWishStatusAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new ApiException(HttpStatusCode.Conflict, "Al aangepast"));
        _api.DeleteProductWishAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>())
            .Returns(Texts.ProductWishMarkDeclined, Texts.Delete);
        var sut = await LoadedAsync();

        await sut.ShowActionsCommand.ExecuteAsync(sut.Wishes[0]);
        await sut.ShowActionsCommand.ExecuteAsync(sut.Wishes[0]);
        await sut.ShowActionsCommand.ExecuteAsync(new ProductWishRow(_mate, 1, "", true, true, HasActions: false));

        await _dialogs.Received(1).ToastAsync("Al aangepast");
        await _dialogs.Received(1).ToastAsync(Texts.ProductWishActionFailed);
        sut.Wishes.Should().ContainSingle();
        await _dialogs.Received(2).ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>());
    }

    [TestMethod]
    public async Task Actions_AdminReopensADeclinedWish_AndDeleteCanBeCancelled()
    {
        var declined = Wish("Absint", 1, 1, canDelete: true, status: ProductWishStatus.Declined) with { StatusChangedOn = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc) };
        _api.GetProductWishesAsync(ProductWishStatus.Declined, Arg.Any<CancellationToken>())
            .Returns(new ProductWishList { Items = [declined], CanManage = true });
        _api.GetProductWishesAsync(ProductWishStatus.Added, Arg.Any<CancellationToken>())
            .Returns(new ProductWishList { Items = [Wish("Cola", 3, 1, status: ProductWishStatus.Added) with { StatusChangedOn = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc) }] });
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>())
            .Returns(Texts.Delete, Texts.ProductWishReopen);
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(false);
        var sut = await LoadedAsync();
        await sut.SetStatusFilterCommand.ExecuteAsync(ProductWishStatus.Declined);
        sut.Wishes[0].Meta.Should().Contain(Texts.ProductWishDeclinedOn);

        await sut.ShowActionsCommand.ExecuteAsync(sut.Wishes[0]);
        await sut.ShowActionsCommand.ExecuteAsync(sut.Wishes[0]);

        await _api.DidNotReceiveWithAnyArgs().DeleteProductWishAsync(default);
        await _api.Received(1).SetProductWishStatusAsync(declined.Id, ProductWishStatus.Open, Arg.Any<CancellationToken>());
        await _dialogs.Received(2).ActionSheetAsync("Absint", Texts.Cancel, Texts.Delete, Texts.ProductWishMarkAdded, Texts.ProductWishReopen);

        await sut.SetStatusFilterCommand.ExecuteAsync(ProductWishStatus.Added);
        sut.Wishes[0].Meta.Should().Contain(Texts.ProductWishAddedOn);
    }
}
