using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>One card on Kassa's "Vandaag" strip: an event of today or a date poll you haven't answered.</summary>
public sealed record TodayItem(
    Guid Id,
    bool IsPoll,
    string Title,
    string Badge,
    string Detail,
    string Status,
    bool CanAnswer,
    bool CanAccept,
    bool IsGoing)
{
    public bool IsEvent => !IsPoll;
    public bool HasStatus => Status.Length > 0;
    public string Route => IsPoll ? $"events/polls/{Id}" : $"events/{Id}";
    public string Icon => IsPoll ? Icons.ChartBar : Icons.Calendar;

    /// <summary>For screen readers.</summary>
    public string Description => string.Join(", ", new[] { IsPoll ? Texts.TodayPoll : null, Title, Badge, Detail, Status }
        .Where(p => !string.IsNullOrEmpty(p)));
}

/// <summary>
/// "Vandaag" on Kassa, like the website's POS: today's events with your RSVP (answer right on the card) and the
/// date polls you haven't answered. Members and admins only (kiosks are shared, guests and review accounts can't
/// answer). Hidden until the next day with the close button; a failed load just hides it.
/// </summary>
public sealed partial class TodayStripViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    ISettingsStore settings,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    IHaptics haptics,
    TimeProvider timeProvider,
    ILogger<TodayStripViewModel> logger) : ObservableObject
{
    /// <summary>Settings key (per user) holding the day (yyyy-MM-dd) the strip was hidden.</summary>
    public const string DismissedKeyPrefix = "today.dismissed.";

    private string? _date;
    private bool _loading;

    public ObservableCollection<TodayItem> Items { get; } = [];

    [ObservableProperty]
    public partial bool IsVisible { get; set; }

    [ObservableProperty]
    public partial Guid? Answering { get; set; }

    /// <summary>"Gefeliciteerd, Sanne en Bram!" (or for you) when it is a member's birthday; null otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBirthdays))]
    public partial string? BirthdayText { get; set; }

    public bool HasBirthdays => BirthdayText is not null;

    /// <summary>Members and admins; not kiosks, guests or review accounts.</summary>
    public bool IsMember =>
        currentUser.User is { } user &&
        (user.IsInRole(RoleNames.User) || user.IsInRole(RoleNames.Admin)) &&
        !user.IsInRole(RoleNames.Kiosk) && !user.ReadOnly && !user.MembershipPending;

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_loading)
        {
            return;
        }
        if (!IsMember)
        {
            Clear();
            return;
        }
        _loading = true;
        try
        {
            var today = await api.GetTodayAsync();
            _date = today.Date;
            if (settings.Get(DismissedKey) == today.Date)
            {
                Clear();
                return;
            }
            var now = timeProvider.GetUtcNow().UtcDateTime;
            Items.Clear();
            foreach (var e in today.Events)
            {
                Items.Add(FromEvent(e, now));
            }
            foreach (var poll in today.OpenPolls)
            {
                Items.Add(FromPoll(poll));
            }
            BirthdayText = DescribeBirthdays(today.Birthdays, currentUser.User?.Id);
            IsVisible = Items.Count > 0 || HasBirthdays;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Nothing is better than an error on Kassa.
            logger.LogInformation(ex, "Loading today's events failed");
            Clear();
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>"Sanne", "Sanne en Bram", "Sanne, Bram en Lotte".</summary>
    internal static string JoinNames(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "",
        1 => names[0],
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} en {names[^1]}",
    };

    /// <summary>The birthday line: yours first, then the others' names joined the Dutch way.</summary>
    internal static string? DescribeBirthdays(IReadOnlyList<TodayBirthday> birthdays, string? myId)
    {
        if (birthdays.Count == 0)
        {
            return null;
        }
        var others = birthdays.Where(b => b.UserId != myId).Select(b => b.Name).ToList();
        if (others.Count < birthdays.Count)
        {
            return others.Count == 0 ? Texts.BirthdayYou : Texts.BirthdayYouAnd(JoinNames(others));
        }
        return Texts.BirthdayCongrats(JoinNames(others));
    }

    [RelayCommand]
    private void Dismiss()
    {
        haptics.Selection();
        if (_date is not null)
        {
            settings.Set(DismissedKey, _date);
        }
        Clear();
    }

    [RelayCommand]
    private Task OpenAsync(TodayItem item) => navigator.OpenAsync(item.Route);

    [RelayCommand]
    private Task AcceptAsync(TodayItem item) => RespondAsync(item, EventResponse.Accepted);

    [RelayCommand]
    private Task DeclineAsync(TodayItem item) => RespondAsync(item, EventResponse.Declined);

    private async Task RespondAsync(TodayItem item, string status)
    {
        if (Answering is not null || !item.CanAnswer)
        {
            return;
        }
        Answering = item.Id;
        try
        {
            await api.RespondToEventAsync(item.Id, status);
            haptics.Success();
            var accepted = status == EventResponse.Accepted;
            var index = Items.IndexOf(item);
            if (index >= 0)
            {
                Items[index] = item with
                {
                    CanAnswer = false,
                    CanAccept = false,
                    IsGoing = accepted,
                    Status = accepted ? Texts.TodayGoing : Texts.TodayNotGoing
                };
            }
        }
        catch (ApiException ex) when ((int)ex.StatusCode is >= 400 and < 500)
        {
            haptics.Error();
            await dialogs.AlertAsync(Texts.Error, string.IsNullOrWhiteSpace(ex.Message) ? Texts.TodayRsvpFailed : ex.Message);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Answering event {EventId} from Kassa failed", item.Id);
            haptics.Error();
            await dialogs.AlertAsync(Texts.Error, Texts.TodayRsvpFailed);
        }
        finally
        {
            Answering = null;
        }
    }

    internal static TodayItem FromEvent(EventItem e, DateTime nowUtc)
    {
        var running = e.StartDateTime <= nowUtc;
        var until = string.Format(Display.Dutch, Texts.TodayUntilFormat, Display.ToLocal(e.EndDateTime).ToString("HH:mm", Display.Dutch));
        var detail = string.IsNullOrWhiteSpace(e.LocationName) ? until : $"{until} · {e.LocationName}";
        var (status, canAnswer) = e.UserResponse switch
        {
            EventResponse.Accepted => (Texts.TodayGoing, false),
            EventResponse.Declined => (Texts.TodayNotGoing, false),
            _ when e.ResponsesClosed => (Texts.TodayClosed, false),
            _ => (e.IsFull ? Texts.TodayFull : Texts.TodayQuestion, true)
        };
        return new TodayItem(
            e.Id,
            IsPoll: false,
            e.Title,
            Badge: running ? Texts.TodayNow : Display.ToLocal(e.StartDateTime).ToString("HH:mm", Display.Dutch),
            detail,
            status,
            CanAnswer: canAnswer,
            CanAccept: canAnswer && !e.IsFull,
            IsGoing: e.UserResponse == EventResponse.Accepted);
    }

    internal static TodayItem FromPoll(EventPollItem poll) =>
        new(
            poll.Id,
            IsPoll: true,
            poll.Title,
            Badge: Texts.TodayPoll,
            Detail: poll.Deadline is { } deadline
                ? string.Format(Display.Dutch, Texts.TodayPollDeadlineFormat, Display.WeekdayDateTime(deadline))
                : Texts.TodayPollNoDeadline,
            Status: "",
            CanAnswer: false,
            CanAccept: false,
            IsGoing: false);

    private string DismissedKey => DismissedKeyPrefix + (currentUser.User?.Id ?? "");

    private void Clear()
    {
        Items.Clear();
        BirthdayText = null;
        IsVisible = false;
    }

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
