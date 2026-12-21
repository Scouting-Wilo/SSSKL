using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A wish in the list: its place in the ranking, who asked, and your vote.</summary>
public sealed record ProductWishRow(ProductWishItem Wish, int Rank, string Meta, bool ShowsRank, bool CanVote, bool HasActions)
{
    public string Name => Wish.Name;
    public string? Note => string.IsNullOrWhiteSpace(Wish.Note) ? null : Wish.Note;
    public bool HasNote => Note is not null;
    public string RankText => Rank.ToString(CultureInfo.InvariantCulture);
    public bool IsTop => Rank <= 3;
    public string VotesText => Wish.VoteCount.ToString(CultureInfo.InvariantCulture);
    public bool HasVoted => Wish.HasVoted;
    public string VoteIcon => Icons.ThumbUp;

    public string Description => string.Format(CultureInfo.InvariantCulture, Texts.ProductWishDescriptionFormat,
        Wish.Name, Wish.VoteCount, HasVoted ? Texts.ProductWishYouVoted : "");
}

/// <summary>
/// "Productwensen" (SPA product-wishes): members suggest products for the bar and upvote each other's wishes; the
/// list is the ranking. Admins mark a wish as added (everyone who wanted it gets a push) or declined.
/// </summary>
public sealed partial class ProductWishesViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IUserDialogs dialogs,
    IHaptics haptics,
    ILogger<ProductWishesViewModel> logger) : ObservableObject
{
    /// <summary>The API refuses longer (ProductWish).</summary>
    public const int MaxNameLength = 100;
    public const int MaxNoteLength = 300;

    private List<ProductWishItem> _items = [];
    private bool _busy;

    public ObservableCollection<ProductWishRow> Wishes { get; } = [];

    [ObservableProperty]
    public partial string Status { get; set; } = ProductWishStatus.Open;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowSkeleton))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowSkeleton))]
    public partial bool HasLoaded { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSkeleton))]
    public partial bool HasLoadError { get; set; }

    /// <summary>Admins: may change the status of wishes.</summary>
    [ObservableProperty]
    public partial bool CanManage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial string NewName { get; set; } = "";

    [ObservableProperty]
    public partial string NewNote { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial bool IsAdding { get; set; }

    public bool ShowSkeleton => IsLoading && !HasLoaded && !HasLoadError;

    public bool IsEmpty => HasLoaded && !IsLoading && Wishes.Count == 0;

    /// <summary>Review accounts only look: no form, no votes.</summary>
    public bool IsReadOnly => currentUser.User?.ReadOnly ?? false;

    public bool CanAdd => !IsReadOnly;

    public string EmptyTitle => Status switch
    {
        ProductWishStatus.Added => Texts.ProductWishesEmptyAdded,
        ProductWishStatus.Declined => Texts.ProductWishesEmptyDeclined,
        _ => Texts.ProductWishesEmpty,
    };

    [RelayCommand]
    public async Task LoadAsync()
    {
        HasLoadError = false;
        IsLoading = true;
        var status = Status;
        try
        {
            var list = await api.GetProductWishesAsync(status);
            if (status != Status)
            {
                return;
            }
            CanManage = list.CanManage;
            _items = list.Items.ToList();
            HasLoaded = true;
            Rebuild();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Loading the product wishes failed");
            HasLoadError = await LoadFailure.ReportAsync(dialogs, haptics, HasLoaded);
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    [RelayCommand]
    private async Task SetStatusFilterAsync(string status)
    {
        if (status == Status)
        {
            return;
        }
        Status = status;
        OnPropertyChanged(nameof(EmptyTitle));
        _items = [];
        Rebuild();
        await LoadAsync();
    }

    private bool CanAddWish() => !IsAdding && NewName.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanAddWish))]
    private async Task AddAsync()
    {
        var name = NewName.Trim();
        if (name.Length > MaxNameLength)
        {
            await dialogs.ToastAsync(string.Format(CultureInfo.InvariantCulture, Texts.ProductWishNameTooLongFormat, MaxNameLength));
            return;
        }
        var note = NewNote.Trim();
        if (note.Length > MaxNoteLength)
        {
            note = note[..MaxNoteLength];
        }

        IsAdding = true;
        try
        {
            var created = await api.CreateProductWishAsync(new ProductWishCreate { Name = name, Note = note.Length == 0 ? null : note });
            haptics.Success();
            NewName = "";
            NewNote = "";
            await dialogs.ToastAsync(Texts.ProductWishAdded);
            if (Status == ProductWishStatus.Open)
            {
                _items.Add(created);
                Rebuild();
            }
            else
            {
                await SetStatusFilterAsync(ProductWishStatus.Open);
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Adding a product wish failed");
            haptics.Error();
            await dialogs.AlertAsync(Texts.ProductWishAddFailed, ProblemText(ex));
        }
        finally
        {
            IsAdding = false;
        }
    }

    [RelayCommand]
    private async Task ToggleVoteAsync(ProductWishRow row)
    {
        if (_busy || !row.CanVote)
        {
            return;
        }
        _busy = true;
        try
        {
            haptics.Selection();
            Replace(await api.ToggleProductWishVoteAsync(row.Wish.Id));
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Voting on a product wish failed");
            haptics.Error();
            await dialogs.ToastAsync(ProblemText(ex));
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Admins: added / declined / open again; the creator or an admin: delete.</summary>
    [RelayCommand]
    private async Task ShowActionsAsync(ProductWishRow row)
    {
        if (_busy || !row.HasActions)
        {
            return;
        }
        var buttons = new List<string>();
        if (CanManage)
        {
            if (row.Wish.Status != ProductWishStatus.Added) buttons.Add(Texts.ProductWishMarkAdded);
            if (row.Wish.Status != ProductWishStatus.Declined) buttons.Add(Texts.ProductWishMarkDeclined);
            if (row.Wish.Status != ProductWishStatus.Open) buttons.Add(Texts.ProductWishReopen);
        }
        var choice = await dialogs.ActionSheetAsync(row.Name, Texts.Cancel, row.Wish.CanDelete ? Texts.Delete : null, [.. buttons]);
        if (choice == Texts.ProductWishMarkAdded) await SetWishStatusAsync(row, ProductWishStatus.Added);
        else if (choice == Texts.ProductWishMarkDeclined) await SetWishStatusAsync(row, ProductWishStatus.Declined);
        else if (choice == Texts.ProductWishReopen) await SetWishStatusAsync(row, ProductWishStatus.Open);
        else if (choice == Texts.Delete) await DeleteAsync(row);
    }

    private async Task SetWishStatusAsync(ProductWishRow row, string status)
    {
        _busy = true;
        try
        {
            await api.SetProductWishStatusAsync(row.Wish.Id, status);
            haptics.Success();
            // It moves to another filter.
            _items.RemoveAll(w => w.Id == row.Wish.Id);
            Rebuild();
            await dialogs.ToastAsync(Texts.ProductWishStatusSaved);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Changing the status of a product wish failed");
            haptics.Error();
            await dialogs.ToastAsync(ProblemText(ex));
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task DeleteAsync(ProductWishRow row)
    {
        if (!await dialogs.ConfirmAsync(Texts.ProductWishDelete,
                string.Format(CultureInfo.InvariantCulture, Texts.ProductWishDeleteConfirmFormat, row.Name), Texts.Delete, Texts.Cancel))
        {
            return;
        }
        _busy = true;
        try
        {
            await api.DeleteProductWishAsync(row.Wish.Id);
            _items.RemoveAll(w => w.Id == row.Wish.Id);
            Rebuild();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Deleting a product wish failed");
            haptics.Error();
            await dialogs.ToastAsync(ProblemText(ex));
        }
        finally
        {
            _busy = false;
        }
    }

    private void Replace(ProductWishItem updated)
    {
        var index = _items.FindIndex(w => w.Id == updated.Id);
        if (index >= 0)
        {
            _items[index] = updated;
        }
        Rebuild();
    }

    /// <summary>Most votes first, then oldest first, like the API.</summary>
    public static IReadOnlyList<ProductWishItem> Rank(IEnumerable<ProductWishItem> wishes) =>
        wishes.OrderByDescending(w => w.VoteCount).ThenBy(w => w.CreatedOn).ToList();

    private void Rebuild()
    {
        var now = DateTime.UtcNow;
        var ranked = Rank(_items);
        _items = ranked.ToList();
        Wishes.Clear();
        for (var i = 0; i < ranked.Count; i++)
        {
            var wish = ranked[i];
            Wishes.Add(new ProductWishRow(
                wish,
                i + 1,
                Meta(wish, now),
                ShowsRank: wish.Status == ProductWishStatus.Open,
                CanVote: wish.Status == ProductWishStatus.Open && !IsReadOnly,
                HasActions: CanManage || wish.CanDelete));
        }
        OnPropertyChanged(nameof(IsEmpty));
    }

    private static string Meta(ProductWishItem wish, DateTime now)
    {
        var meta = string.Format(CultureInfo.InvariantCulture, Texts.ProductWishByFormat, wish.CreatedByName ?? "?",
            Display.FriendlyDay(wish.CreatedOn, now));
        if (wish.StatusChangedOn is { } changed && wish.Status != ProductWishStatus.Open)
        {
            var label = wish.Status == ProductWishStatus.Added ? Texts.ProductWishAddedOn : Texts.ProductWishDeclinedOn;
            meta += $" · {label} {Display.FriendlyDay(changed, now)}";
        }
        return meta;
    }

    private static string ProblemText(Exception ex) =>
        ex is ApiException { StatusCode: System.Net.HttpStatusCode.Conflict or System.Net.HttpStatusCode.BadRequest } api
            ? api.Message
            : Texts.ProductWishActionFailed;

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
