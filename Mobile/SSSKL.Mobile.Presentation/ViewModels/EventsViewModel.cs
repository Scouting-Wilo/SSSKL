using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A small avatar (initials or picture) in a row of attendees.</summary>
public sealed record AvatarItem(string Initials, string? PictureUrl);

/// <summary>An event card: image, title, start, location, your response and the first attendees.</summary>
public sealed record EventRow(
    Guid Id, string Title, string? ImageUrl, string DateText, string? Location, bool IsPast, string? UserResponse,
    string AttendeesText, IReadOnlyList<AvatarItem> Attendees, int MoreAttendees)
{
    public const int AvatarCount = 3;

    public static EventRow From(EventItem item, DateTime nowUtc, AppEndpoints endpoints) => new(
        item.Id, item.Title, endpoints.ResolveApiUrl(item.ImageUrl), Display.DateTimeMedium(item.StartDateTime),
        string.IsNullOrWhiteSpace(item.LocationName) ? null : item.LocationName,
        EventTime.IsPast(item.EndDateTime, nowUtc), item.UserResponse,
        Texts.AttendeeCount(item.AcceptedUsers.Count),
        item.AcceptedUsers.Take(AvatarCount)
            .Select(u => new AvatarItem(UserItemViewModel.InitialsOf(u.UserName), endpoints.ResolveApiUrl(u.ProfilePictureUrl)))
            .ToList(),
        Math.Max(0, item.AcceptedUsers.Count - AvatarCount));

    public bool HasImage => ImageUrl is not null;
    public bool HasNoImage => ImageUrl is null;
    public bool HasLocation => Location is not null;
    public bool IsAccepted => UserResponse == EventResponse.Accepted;
    public bool IsDeclined => UserResponse == EventResponse.Declined;
    public bool HasMoreAttendees => MoreAttendees > 0;
    public string MoreAttendeesText => $"+{MoreAttendees}";

    public string AccessibleText => string.Join(", ", new[]
    {
        Title, DateText, Location, IsPast ? Texts.Past : null,
        IsAccepted ? Texts.Attending : IsDeclined ? Texts.NotAttending : null, AttendeesText
    }.Where(p => !string.IsNullOrEmpty(p)));
}

internal static class EventTime
{
    public static bool IsPast(DateTime endUtc, DateTime nowUtc) =>
        (endUtc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(endUtc, DateTimeKind.Utc) : endUtc.ToUniversalTime()) < nowUtc;
}

/// <summary>
/// Events (SPA events): upcoming events, or all of them, a page at a time. Members (User, Admin) can add
/// one in the native form (events/new). Above them, members see the date polls ("Peilingen"): open ones, and
/// closed ones whose event they still have to plan; a new poll opens the SPA's form.
/// </summary>
public sealed partial class EventsViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    AppEndpoints endpoints,
    TimeProvider time,
    IExternalLauncher launcher,
    IShareService share,
    ILogger<EventsViewModel> logger) : PagedListViewModel<EventRow>(dialogs, logger)
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsAll))]
    public partial bool FutureOnly { get; set; } = true;

    public bool ShowsAll => !FutureOnly;

    /// <summary>How many polls the list asks for; the rest are on the website.</summary>
    public const int PollCount = 20;

    public ObservableCollection<EventPollRow> Polls { get; } = [];

    public bool HasPolls => Polls.Count > 0;

    /// <summary>The polls section: members only (guests can't see polls), unless admins switched polls off.</summary>
    public bool ShowsPolls => CanCreate && currentUser.IsFeatureEnabled(AppFeatures.EventPolls);

    /// <summary>
    /// The "Peilingen" section above the events: only while there are polls to show. A new poll starts from the
    /// toolbar, which shows whenever <see cref="ShowsPolls"/> does.
    /// </summary>
    public bool ShowsPollsSection => ShowsPolls && HasPolls;

    /// <summary>Like the SPA's events/new route: User and Admin.</summary>
    public bool CanCreate => currentUser.User is { } user && (user.IsInRole(RoleNames.Admin) || user.IsInRole(RoleNames.User));

    protected override async Task<(IReadOnlyList<EventRow> Items, int Total)> FetchAsync(int skip, int take)
    {
        var page = await api.GetEventsAsync(skip, take, FutureOnly);
        var now = time.GetUtcNow().UtcDateTime;
        return (page.Items.Select(e => EventRow.From(e, now, endpoints)).ToList(), page.TotalCount);
    }

    protected override object KeyOf(EventRow item) => item.Id;

    protected override async Task OnLoadedAsync()
    {
        OnPropertyChanged(nameof(CanCreate));
        OnPropertyChanged(nameof(ShowsPolls));
        await LoadPollsAsync();
    }

    /// <summary>Quietly: the events still show when the polls can't be loaded.</summary>
    private async Task LoadPollsAsync()
    {
        if (!ShowsPolls)
        {
            Polls.Clear();
            OnPropertyChanged(nameof(HasPolls));
        OnPropertyChanged(nameof(ShowsPollsSection));
            return;
        }
        try
        {
            var page = await api.GetEventPollsAsync(0, PollCount);
            Polls.Clear();
            // Null only from test doubles that don't know about polls.
            foreach (var poll in (page?.Items ?? []).Where(EventPollRow.IsListed))
            {
                Polls.Add(EventPollRow.From(poll));
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Logger.LogWarning(ex, "Loading the date polls failed");
        }
        OnPropertyChanged(nameof(HasPolls));
        OnPropertyChanged(nameof(ShowsPollsSection));
    }

    [RelayCommand]
    private Task OpenPollAsync(EventPollRow row) => navigator.OpenAsync($"events/polls/{row.Id}");

    /// <summary>The poll form is the SPA's.</summary>
    [RelayCommand]
    private Task NewPollAsync() => navigator.OpenWebAsync("events/polls/new");

    [RelayCommand]
    private Task SetFutureOnlyAsync(bool futureOnly)
    {
        if (futureOnly == FutureOnly)
        {
            return Task.CompletedTask;
        }
        FutureOnly = futureOnly;
        return LoadAsync();
    }

    [RelayCommand]
    private Task OpenAsync(EventRow row) => navigator.OpenAsync($"events/{row.Id}");

    [RelayCommand]
    private Task NewEventAsync() => navigator.OpenAsync("events/new");

    /// <summary>
    /// Subscribes to your personal calendar feed: in the phone's calendar app (webcal://, iOS Agenda and most Android
    /// calendar apps), in Google Calendar (its "add by URL" page), or by sharing the link.
    /// </summary>
    [RelayCommand]
    private async Task SubscribeCalendarAsync()
    {
        CalendarFeed feed;
        try
        {
            feed = await api.GetCalendarFeedAsync();
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Logger.LogWarning(ex, "Loading the calendar feed failed");
            await Dialogs.AlertAsync(Texts.Error, Texts.LoadFailed);
            return;
        }

        var https = new Uri(endpoints.ResolveApiUrl(feed.Path)!);
        var choice = await Dialogs.ActionSheetAsync(Texts.CalendarSubscribeHint, Texts.Cancel, null,
            Texts.CalendarOpenApp, Texts.CalendarGoogle, Texts.CalendarShareLink);
        if (choice == Texts.CalendarOpenApp)
        {
            await launcher.OpenAsync(CalendarLinks.Webcal(https));
        }
        else if (choice == Texts.CalendarGoogle)
        {
            await launcher.OpenAsync(CalendarLinks.GoogleCalendar(https));
        }
        else if (choice == Texts.CalendarShareLink)
        {
            await share.ShareAsync(Texts.CalendarSubscribe, Texts.CalendarShareText, https);
        }
    }
}

/// <summary>Links that subscribe a calendar app to a feed.</summary>
public static class CalendarLinks
{
    /// <summary>The feed as webcal://, which calendar apps open as a subscription.</summary>
    public static Uri Webcal(Uri feed) => new UriBuilder(feed) { Scheme = "webcal", Port = feed.IsDefaultPort ? -1 : feed.Port }.Uri;

    /// <summary>Google Calendar's page that adds a calendar by URL (it wants the webcal form).</summary>
    public static Uri GoogleCalendar(Uri feed) =>
        new($"https://calendar.google.com/calendar/r?cid={Uri.EscapeDataString(Webcal(feed).ToString())}");
}
