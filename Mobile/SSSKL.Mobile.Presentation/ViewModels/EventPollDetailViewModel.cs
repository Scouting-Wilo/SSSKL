using System.Collections.ObjectModel;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A poll in the "Peilingen" list on the events page.</summary>
public sealed record EventPollRow(Guid Id, string Title, string StatusText, string DetailText, bool IsOpen, bool HasAnswered)
{
    public static EventPollRow From(EventPollItem poll)
    {
        var status = poll.EventId is not null ? Texts.PollEventCreated
            : poll.VotingClosed ? Texts.PollClosed
            : poll.HasAnswered ? Texts.PollAnswered
            : Texts.PollNotAnswered;
        var detail = !poll.VotingClosed && poll.Deadline is { } deadline
            ? Texts.PollDeadline(Display.DateTimeMedium(deadline))
            : Texts.PollRespondents(poll.RespondentCount);
        return new EventPollRow(poll.Id, poll.Title, status, detail, !poll.VotingClosed, poll.HasAnswered);
    }

    /// <summary>Open polls, and closed ones whose event you still have to create.</summary>
    public static bool IsListed(EventPollItem poll) => !poll.IsClosed || (poll.CanManage && poll.EventId is null);

    /// <summary>Open and not answered yet: highlighted.</summary>
    public bool NeedsAnswer => IsOpen && !HasAnswered;

    public string AccessibleText => $"{Texts.Poll}: {Title}, {StatusText}, {DetailText}";
}

/// <summary>One date of a poll: the counts, who answered what, and your Ja/Misschien/Nee.</summary>
public sealed partial class EventPollOptionRow : ObservableObject
{
    private readonly Func<EventPollOptionRow, string, Task> _answer;

    public EventPollOptionRow(EventPollOptionItem option, bool canAnswer, bool isChosen, bool isBest, Func<EventPollOptionRow, string, Task> answer)
    {
        _answer = answer;
        Id = option.Id;
        DateText = DateTextOf(option.StartDateTime, option.EndDateTime);
        CountsText = Texts.PollCounts(option.YesCount, option.MaybeCount, option.NoCount);
        YesNames = Names(option.YesUsers);
        MaybeNames = Names(option.MaybeUsers);
        NoNames = Names(option.NoUsers);
        UserAnswer = option.UserAnswer;
        CanAnswer = canAnswer;
        IsChosen = isChosen;
        IsBest = isBest;
    }

    public Guid Id { get; }
    public string DateText { get; }
    public string CountsText { get; }
    public string YesNames { get; }
    public string MaybeNames { get; }
    public string NoNames { get; }
    public bool CanAnswer { get; }
    public bool IsChosen { get; }
    /// <summary>The most yes answers (open polls only).</summary>
    public bool IsBest { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsYes), nameof(IsMaybe), nameof(IsNo), nameof(AccessibleText))]
    public partial string? UserAnswer { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnswerCommand))]
    public partial bool IsBusy { get; set; }

    public bool IsYes => UserAnswer == EventPollAnswer.Yes;
    public bool IsMaybe => UserAnswer == EventPollAnswer.Maybe;
    public bool IsNo => UserAnswer == EventPollAnswer.No;
    public bool HasYes => YesNames.Length > 0;
    public bool HasMaybe => MaybeNames.Length > 0;
    public bool HasNo => NoNames.Length > 0;
    public string YesNamesText => $"{Texts.PollYes}: {YesNames}";
    public string MaybeNamesText => $"{Texts.PollMaybe}: {MaybeNames}";
    public string NoNamesText => $"{Texts.PollNo}: {NoNames}";

    public string AccessibleText => string.Join(", ", new[]
    {
        DateText, IsChosen ? Texts.PollChosen : null, CountsText,
        UserAnswer is null ? null : AnswerText(UserAnswer)
    }.Where(p => !string.IsNullOrEmpty(p)));

    private bool CanAnswerNow() => CanAnswer && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanAnswerNow))]
    private Task AnswerAsync(string answer) => _answer(this, answer);

    public static string AnswerText(string answer) => answer switch
    {
        EventPollAnswer.Yes => Texts.PollYes,
        EventPollAnswer.Maybe => Texts.PollMaybe,
        EventPollAnswer.No => Texts.PollNo,
        _ => answer
    };

    /// <summary>"za 10 jan 2027, 19:00" or "za 10 jan 2027, 19:00 – 22:00" (another day: the end's date too).</summary>
    public static string DateTextOf(DateTime startUtc, DateTime? endUtc)
    {
        var start = Display.ToLocal(startUtc);
        var text = start.ToString("ddd d MMM yyyy, HH:mm", Display.Dutch);
        if (endUtc is not { } endValue)
        {
            return text;
        }
        var end = Display.ToLocal(endValue);
        return end.Date == start.Date
            ? $"{text} – {end.ToString("HH:mm", Display.Dutch)}"
            : $"{text} – {end.ToString("ddd d MMM, HH:mm", Display.Dutch)}";
    }

    private static string Names(IReadOnlyList<EventMember> users) => string.Join(", ", users.Select(u => u.UserName));
}

/// <summary>
/// A date poll (SPA events/polls/{id}): answer Ja/Misschien/Nee per date and see who answered what. Its creator
/// and admins close it on a date and plan the event in the native form (events/new?pollId=); the poll's form
/// (edit) stays in the SPA.
/// </summary>
public sealed partial class EventPollDetailViewModel(
    ISssklApi api,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    IHaptics haptics,
    ILogger<EventPollDetailViewModel> logger) : ObservableObject
{
    private Guid _id;
    private EventPollItem? _poll;

    public ObservableCollection<EventPollOptionRow> Options { get; } = [];

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFound))]
    public partial bool HasLoaded { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFound))]
    public partial bool IsNotFound { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDescription))]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    public partial string CreatorText { get; set; } = "";

    [ObservableProperty]
    public partial string StatusText { get; set; } = "";

    [ObservableProperty]
    public partial string RespondentsText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDeadline))]
    public partial string? DeadlineText { get; set; }

    [ObservableProperty]
    public partial bool CanAnswer { get; set; }

    [ObservableProperty]
    public partial bool ShowsVotingClosed { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsManage))]
    public partial bool CanClose { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsManage))]
    public partial bool CanCreateEvent { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsManage))]
    public partial bool CanManage { get; set; }

    [ObservableProperty]
    public partial bool HasEvent { get; set; }

    public bool IsFound => HasLoaded && !IsNotFound;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool HasDeadline => DeadlineText is not null;
    public bool ShowsManage => CanManage;

    public void Initialize(Guid id) => _id = id;

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            Apply(await api.GetEventPollAsync(_id));
            IsNotFound = false;
            HasLoaded = true;
        }
        catch (ApiException ex) when (ex.StatusCode is HttpStatusCode.NotFound)
        {
            IsNotFound = true;
            HasLoaded = true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Loading poll {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.LoadFailed);
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
        }
    }

    private void Apply(EventPollItem poll)
    {
        _poll = poll;
        Title = poll.Title;
        Description = poll.Description;
        CreatorText = Texts.PollBy(poll.CreatorName);
        StatusText = poll.EventId is not null ? Texts.PollEventCreated : poll.IsClosed ? Texts.PollClosed : Texts.PollOpen;
        RespondentsText = Texts.PollRespondents(poll.RespondentCount);
        DeadlineText = !poll.IsClosed && poll.Deadline is { } deadline
            ? poll.VotingClosed ? Texts.PollDeadlinePassed : Texts.PollDeadline(Display.DateTimeMedium(deadline))
            : null;
        CanAnswer = !poll.VotingClosed;
        ShowsVotingClosed = poll.VotingClosed;
        CanManage = poll.CanManage;
        CanClose = poll.CanManage && !poll.IsClosed;
        CanCreateEvent = poll.CanManage && poll.IsClosed && poll.EventId is null;
        HasEvent = poll.EventId is not null;

        var mostYes = poll.IsClosed ? 0 : poll.Options.Select(o => o.YesCount).DefaultIfEmpty(0).Max();
        Options.Clear();
        foreach (var option in poll.Options)
        {
            Options.Add(new EventPollOptionRow(option, CanAnswer, option.Id == poll.ChosenOptionId,
                mostYes > 0 && option.YesCount == mostYes, AnswerAsync));
        }
    }

    private async Task AnswerAsync(EventPollOptionRow row, string answer)
    {
        if (row.UserAnswer == answer)
        {
            return;
        }
        var previous = row.UserAnswer;
        row.UserAnswer = answer;
        row.IsBusy = true;
        try
        {
            var poll = await api.AnswerEventPollAsync(_id, row.Id, answer);
            haptics.Selection();
            Apply(poll);
        }
        catch (ApiException ex) when (ex.StatusCode is HttpStatusCode.Conflict)
        {
            row.UserAnswer = previous;
            await dialogs.AlertAsync(Texts.Error, string.IsNullOrWhiteSpace(ex.Message) ? Texts.PollDeadlinePassed : ex.Message);
            await LoadAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            row.UserAnswer = previous;
            logger.LogWarning(ex, "Answering poll {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.PollAnswerFailed);
        }
        finally
        {
            row.IsBusy = false;
        }
    }

    /// <summary>Asks which date it becomes, then closes the poll on it.</summary>
    [RelayCommand]
    private async Task CloseAsync()
    {
        if (_poll is not { } poll || !CanClose)
        {
            return;
        }
        var choices = Options.Select(o => o.DateText).ToArray();
        var choice = await dialogs.ActionSheetAsync(Texts.PollCloseTitle, Texts.Cancel, null, choices);
        var option = Options.FirstOrDefault(o => o.DateText == choice);
        if (option is null)
        {
            return;
        }
        try
        {
            Apply(await api.CloseEventPollAsync(poll.Id, option.Id));
            await dialogs.ToastAsync(Texts.PollClosedToast);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Closing poll {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.PollCloseFailed);
        }
    }

    /// <summary>The native event form, filled in from the poll and its chosen date.</summary>
    [RelayCommand]
    private Task CreateEventAsync() => navigator.OpenAsync($"events/new?pollId={_id}");

    [RelayCommand]
    private Task OpenEventAsync() =>
        _poll?.EventId is { } eventId ? navigator.OpenAsync($"events/{eventId}") : Task.CompletedTask;

    [RelayCommand]
    private Task EditAsync() => navigator.OpenWebAsync($"events/polls/{_id}/edit");

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!await dialogs.ConfirmAsync(Texts.DeletePoll, Texts.ConfirmDeletePoll, Texts.Delete, Texts.Cancel))
        {
            return;
        }
        try
        {
            await api.DeleteEventPollAsync(_id);
            await dialogs.ToastAsync(Texts.PollDeleted);
            await navigator.CloseAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Deleting poll {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.DeleteFailed);
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
