using System.Collections.ObjectModel;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Events;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A role the event can be limited to, with a checkbox.</summary>
public sealed partial class RoleChoice(string name) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>A member who can be (or is) a co-organiser.</summary>
public sealed record OrganiserChoice(string UserId, string Name, string? PictureUrl)
{
    public string Initials => UserItemViewModel.InitialsOf(Name);
    public string RemoveText => Texts.RemoveOrganiser(Name);
}

/// <summary>
/// The event form (SPA events/new and events/{id}/edit): title, times, response deadline, attendee limit, location
/// (searched through the API, shown on a map), allowed roles, co-organisers and the description as plain text
/// (<see cref="DescriptionText"/>; formatting from the website is kept while the text isn't changed). Members
/// create events; organisers and admins edit them. The image is changed on the event's own page.
/// </summary>
public sealed partial class EventEditViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    IMapsApp maps,
    AppEndpoints endpoints,
    TimeProvider time,
    ILogger<EventEditViewModel> logger) : ObservableObject
{
    /// <summary>Wait this long after the last keystroke before searching.</summary>
    public static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(400);

    /// <summary>The API searches from 3 characters.</summary>
    public const int MinSearchLength = 3;

    public const int MaxOrganiserMatches = 6;

    private Guid? _id;
    private Guid? _pollId;
    private IReadOnlyList<string> _pollRoles = [];
    private string? _creatorId;
    private string _originalDescriptionHtml = "";
    private string _originalDescriptionText = "";
    private IReadOnlyList<OrganiserChoice> _members = [];
    private CancellationTokenSource? _placeSearch;
    private bool _applying;
    // The form as loaded (see Snapshot), to tell whether going back loses anything; null until loaded.
    private string? _baseline;
    private bool _saved;

    public ObservableCollection<PlaceResult> PlaceSuggestions { get; } = [];
    public ObservableCollection<RoleChoice> Roles { get; } = [];
    public ObservableCollection<OrganiserChoice> Organisers { get; } = [];
    public ObservableCollection<OrganiserChoice> OrganiserMatches { get; } = [];

    public bool IsNew => _id is null;
    public string PageTitle => IsNew ? Texts.NewEvent : Texts.EditEvent;

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool HasLoaded { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RepeatMinimumDate), nameof(RepeatMaximumDate), nameof(RepeatPreview))]
    public partial DateTime StartDate { get; set; }

    [ObservableProperty]
    public partial TimeSpan StartTime { get; set; }

    [ObservableProperty]
    public partial DateTime EndDate { get; set; }

    [ObservableProperty]
    public partial TimeSpan EndTime { get; set; }

    [ObservableProperty]
    public partial bool HasDeadline { get; set; }

    [ObservableProperty]
    public partial DateTime DeadlineDate { get; set; }

    [ObservableProperty]
    public partial TimeSpan DeadlineTime { get; set; }

    /// <summary>"Herhalen" (new events only): <see cref="EventRepeat.None"/>, weekly, biweekly or monthly.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Repeats), nameof(RepeatPreview))]
    public partial string Repeat { get; set; } = EventRepeat.None;

    /// <summary>The last day a repeat may fall on.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RepeatPreview))]
    public partial DateTime RepeatUntil { get; set; }

    public bool Repeats => Repeat != EventRepeat.None;
    public DateTime RepeatMinimumDate => StartDate.Date.AddDays(1);
    public DateTime RepeatMaximumDate => StartDate.Date.AddMonths(EventRepeat.MaxMonths);

    /// <summary>"Maakt 8 losse evenementen, de laatste op …", or null without a repeat.</summary>
    public string? RepeatPreview
    {
        get
        {
            if (!Repeats) return null;
            var starts = EventRepeat.Starts(StartDate.Date + StartTime, Repeat, DateOnly.FromDateTime(RepeatUntil));
            if (starts.Count < 2) return null;
            var last = ToUtc(starts[^1].Date, starts[^1].TimeOfDay);
            return Texts.EventRepeatPreview(starts.Count, Display.FriendlyDay(last, time.GetUtcNow().UtcDateTime));
        }
    }

    [RelayCommand]
    private void SetRepeat(string repeat)
    {
        Repeat = repeat;
        if (Repeats && (RepeatUntil.Date < RepeatMinimumDate || RepeatUntil.Date > RepeatMaximumDate))
        {
            RepeatUntil = StartDate.Date.AddMonths(2);
        }
    }

    /// <summary>Empty: no limit.</summary>
    [ObservableProperty]
    public partial string MaxAttendees { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation), nameof(SearchesLocation))]
    public partial string? LocationName { get; set; }

    [ObservableProperty]
    public partial string? LocationAddress { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation), nameof(SearchesLocation), nameof(HasCoordinates))]
    public partial double? Latitude { get; set; }

    [ObservableProperty]
    public partial double? Longitude { get; set; }

    /// <summary>The chosen place on the map; null without coordinates or where the phone can't show maps.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMap))]
    public partial MapPlace? Place { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUseTypedLocation), nameof(UseTypedLocationText))]
    public partial string LocationQuery { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSearchingPlaces { get; set; }

    [ObservableProperty]
    public partial bool HasNoPlaces { get; set; }

    [ObservableProperty]
    public partial string OrganiserQuery { get; set; } = "";

    public bool HasLocation => !string.IsNullOrWhiteSpace(LocationName) || Latitude is not null;
    public bool SearchesLocation => !HasLocation;
    public bool HasCoordinates => Latitude is not null;
    public bool ShowsMap => Place is not null;
    public bool CanUseTypedLocation => LocationQuery.Trim().Length > 0;
    public string UseTypedLocationText => Texts.UseTypedLocation(LocationQuery.Trim());
    public bool HasRoles => Roles.Count > 0;
    public bool HasOrganisers => Organisers.Count > 0;

    /// <summary>Opens the form for a new event (null) or an existing one.</summary>
    /// <param name="pollId">A new event planned from this closed date poll (events/new?pollId=): filled in from it, and linked to it.</param>
    public void Initialize(Guid? id, Guid? pollId = null)
    {
        _id = id;
        _pollId = id is null ? pollId : null;
        OnPropertyChanged(nameof(IsNew));
        OnPropertyChanged(nameof(PageTitle));
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (HasLoaded || IsLoading)
        {
            return;
        }
        IsLoading = true;
        try
        {
            var me = currentUser.User ?? await currentUser.RefreshAsync(CancellationToken.None);
            var rolesTask = LoadQuietlyAsync(() => api.GetRolesAsync(CancellationToken.None), "roles");
            var membersTask = LoadQuietlyAsync(async () => (await api.GetUsersAsync(0, 1000, CancellationToken.None)).Items, "members");
            EventItem? item = null;
            if (_id is { } id)
            {
                item = await api.GetEventAsync(id, CancellationToken.None);
                var isAdmin = me?.IsInRole(RoleNames.Admin) ?? false;
                var isOrganiser = me is not null && (item.CreatorId == me.Id || item.Organisers.Any(o => o.UserId == me.Id));
                if (!isAdmin && !isOrganiser)
                {
                    await dialogs.AlertAsync(Texts.Error, Texts.EditEventNotAllowed);
                    await navigator.CloseAsync();
                    return;
                }
            }

            _members = (await membersTask ?? [])
                .Select(u => new OrganiserChoice(u.Id, u.DisplayName, endpoints.ResolveApiUrl(u.ProfilePictureUrl)))
                .OrderBy(u => u.Name, StringComparer.Create(Display.Dutch, ignoreCase: true))
                .ToList();
            var roles = await rolesTask ?? [];
            if (item is null)
            {
                _creatorId = me?.Id;
                ApplyNew();
                if (_pollId is { } pollId)
                {
                    ApplyPoll(await api.GetEventPollAsync(pollId, CancellationToken.None));
                }
            }
            else
            {
                Apply(item);
            }
            // Roles the event has that the list doesn't (protected ones) stay, so saving doesn't drop them.
            Roles.Clear();
            var selected = item?.RequiredRoles ?? _pollRoles;
            foreach (var name in roles.Select(r => r.Name).Union(selected, StringComparer.Ordinal))
            {
                Roles.Add(new RoleChoice(name) { IsSelected = selected.Contains(name, StringComparer.Ordinal) });
            }
            OnPropertyChanged(nameof(HasRoles));
            _baseline = Snapshot();
            HasLoaded = true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Loading the event form ({Id}) failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.LoadFailed);
            await navigator.CloseAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task<T?> LoadQuietlyAsync<T>(Func<Task<T>> load, string what) where T : class
    {
        try
        {
            return await load();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // The form works without them: no role limits or co-organisers to pick.
            logger.LogWarning(ex, "Loading the {What} for the event form failed", what);
            return null;
        }
    }

    /// <summary>A new event: tomorrow at the next whole hour, for an hour.</summary>
    private void ApplyNew()
    {
        _applying = true;
        var now = Display.ToLocal(time.GetUtcNow().UtcDateTime);
        var start = now.Date.AddDays(1).AddHours(now.Hour + 1);
        StartDate = start.Date;
        StartTime = start.TimeOfDay;
        var end = start.AddHours(1);
        EndDate = end.Date;
        EndTime = end.TimeOfDay;
        DeadlineDate = start.Date;
        DeadlineTime = start.TimeOfDay;
        _applying = false;
    }

    /// <summary>A new event from a date poll: its title, description and chosen date (an hour long without an end).</summary>
    private void ApplyPoll(EventPollItem poll)
    {
        _applying = true;
        Title = poll.Title;
        Description = poll.Description;
        var option = poll.Options.FirstOrDefault(o => o.Id == poll.ChosenOptionId);
        if (option is not null)
        {
            var start = Display.ToLocal(option.StartDateTime);
            var end = option.EndDateTime is { } e ? Display.ToLocal(e) : start.AddHours(1);
            StartDate = start.Date;
            StartTime = start.TimeOfDay;
            EndDate = end.Date;
            EndTime = end.TimeOfDay;
            DeadlineDate = start.Date;
            DeadlineTime = start.TimeOfDay;
        }
        _pollRoles = poll.RequiredRoles;
        _applying = false;
    }

    private void Apply(EventItem item)
    {
        _applying = true;
        _creatorId = item.CreatorId;
        Title = item.Title;
        _originalDescriptionHtml = item.Description;
        _originalDescriptionText = DescriptionText.ToPlainText(item.Description);
        Description = _originalDescriptionText;
        var start = Display.ToLocal(item.StartDateTime);
        var end = Display.ToLocal(item.EndDateTime);
        StartDate = start.Date;
        StartTime = start.TimeOfDay;
        EndDate = end.Date;
        EndTime = end.TimeOfDay;
        HasDeadline = item.ResponseDeadline is not null;
        var deadline = item.ResponseDeadline is { } d ? Display.ToLocal(d) : start;
        DeadlineDate = deadline.Date;
        DeadlineTime = deadline.TimeOfDay;
        MaxAttendees = item.MaxAttendees?.ToString(Display.Dutch) ?? "";
        var place = EventDetailViewModel.PlaceOf(item);
        SetLocation(string.IsNullOrWhiteSpace(item.LocationName) ? null : item.LocationName, null, place?.Latitude, place?.Longitude);

        Organisers.Clear();
        foreach (var organiser in item.Organisers.Where(o => o.UserId != item.CreatorId))
        {
            Organisers.Add(_members.FirstOrDefault(m => m.UserId == organiser.UserId)
                           ?? new OrganiserChoice(organiser.UserId, organiser.UserName, endpoints.ResolveApiUrl(organiser.ProfilePictureUrl)));
        }
        OnPropertyChanged(nameof(HasOrganisers));
        _applying = false;
    }

    // Like the SPA: a start at or after the end moves the end to an hour after the start.
    partial void OnStartDateChanged(DateTime value) => KeepEndAfterStart();

    partial void OnStartTimeChanged(TimeSpan value) => KeepEndAfterStart();

    private void KeepEndAfterStart()
    {
        if (_applying)
        {
            return;
        }
        var start = StartDate.Date + StartTime;
        if (EndDate.Date + EndTime <= start)
        {
            var end = start.AddHours(1);
            EndDate = end.Date;
            EndTime = end.TimeOfDay;
        }
    }

    partial void OnLocationQueryChanged(string value)
    {
        // Cancel the previous search synchronously, so a newer keystroke always takes over at once.
        _placeSearch?.Cancel();
        _placeSearch?.Dispose();
        var search = _placeSearch = new CancellationTokenSource();
        _ = SearchPlacesAsync(value, search);
    }

    private async Task SearchPlacesAsync(string value, CancellationTokenSource search)
    {
        var query = value.Trim();
        HasNoPlaces = false;
        if (query.Length < MinSearchLength)
        {
            PlaceSuggestions.Clear();
            IsSearchingPlaces = false;
            return;
        }
        try
        {
            await Task.Delay(SearchDelay, time, search.Token);
            IsSearchingPlaces = true;
            var places = await api.SearchPlacesAsync(query, search.Token);
            if (search.IsCancellationRequested)
            {
                return;
            }
            PlaceSuggestions.Clear();
            foreach (var place in places)
            {
                PlaceSuggestions.Add(place);
            }
            HasNoPlaces = places.Count == 0;
        }
        catch (OperationCanceledException)
        {
            // A newer keystroke took over.
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Searching places failed");
            PlaceSuggestions.Clear();
            HasNoPlaces = true;
        }
        finally
        {
            if (ReferenceEquals(search, _placeSearch))
            {
                IsSearchingPlaces = false;
            }
        }
    }

    [RelayCommand]
    private void SelectPlace(PlaceResult place)
    {
        SetLocation(place.Name, place.Address, place.Latitude, place.Longitude);
        ResetPlaceSearch();
    }

    /// <summary>The typed text as the location's name, without a place on the map.</summary>
    [RelayCommand]
    private void UseTypedLocation()
    {
        if (!CanUseTypedLocation)
        {
            return;
        }
        SetLocation(LocationQuery.Trim(), null, null, null);
        ResetPlaceSearch();
    }

    [RelayCommand]
    private void ClearLocation() => SetLocation(null, null, null, null);

    private void ResetPlaceSearch()
    {
        _placeSearch?.Cancel();
        LocationQuery = "";
        PlaceSuggestions.Clear();
        HasNoPlaces = false;
    }

    private void SetLocation(string? name, string? address, double? latitude, double? longitude)
    {
        LocationName = name;
        LocationAddress = address;
        Latitude = latitude is not null && longitude is not null ? latitude : null;
        Longitude = Latitude is null ? null : longitude;
        Place = Latitude is { } lat && Longitude is { } lng && maps.CanShowMap ? new MapPlace(lat, lng, name) : null;
    }

    partial void OnOrganiserQueryChanged(string value)
    {
        OrganiserMatches.Clear();
        var query = value.Trim();
        if (query.Length == 0)
        {
            return;
        }
        var chosen = Organisers.Select(o => o.UserId).Append(_creatorId).ToHashSet(StringComparer.Ordinal);
        foreach (var member in _members
                     .Where(m => !chosen.Contains(m.UserId) && m.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                     .Take(MaxOrganiserMatches))
        {
            OrganiserMatches.Add(member);
        }
    }

    [RelayCommand]
    private void AddOrganiser(OrganiserChoice member)
    {
        if (Organisers.All(o => o.UserId != member.UserId))
        {
            Organisers.Add(member);
            OnPropertyChanged(nameof(HasOrganisers));
        }
        OrganiserQuery = "";
    }

    [RelayCommand]
    private void RemoveOrganiser(OrganiserChoice member)
    {
        Organisers.Remove(member);
        OnPropertyChanged(nameof(HasOrganisers));
    }

    /// <summary>The form holds changes that weren't saved (false before it loaded and after a save).</summary>
    public bool HasUnsavedChanges => _baseline is not null && !_saved && Snapshot() != _baseline;

    /// <summary>
    /// The back button (nav bar and Android): closes the form, after "Wijzigingen weggooien?" when something
    /// changed, like the website's forms.
    /// </summary>
    [RelayCommand]
    private async Task CloseAsync()
    {
        if (HasUnsavedChanges &&
            !await dialogs.ConfirmAsync(Texts.UnsavedChangesTitle, Texts.UnsavedChangesMessage, Texts.Discard, Texts.Stay))
        {
            return;
        }
        await navigator.CloseAsync();
    }

    /// <summary>Everything the form sends, as one string to compare with what was loaded.</summary>
    private string Snapshot() => string.Join('\u001f',
    [
        Title, Description, StartDate.Date.ToString("O"), StartTime.ToString(), EndDate.Date.ToString("O"), EndTime.ToString(),
        HasDeadline ? $"{DeadlineDate.Date:O} {DeadlineTime}" : "", MaxAttendees, Repeat, Repeats ? RepeatUntil.Date.ToString("O") : "",
        LocationName ?? "", Latitude?.ToString("R", System.Globalization.CultureInfo.InvariantCulture) ?? "",
        Longitude?.ToString("R", System.Globalization.CultureInfo.InvariantCulture) ?? "",
        string.Join(',', Roles.Where(r => r.IsSelected).Select(r => r.Name)),
        string.Join(',', Organisers.Select(o => o.UserId)),
    ]);

    private bool CanSave() => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (Validate() is { } problem)
        {
            await dialogs.AlertAsync(Texts.Error, problem);
            return;
        }
        var descriptionChanged = Description.Trim() != _originalDescriptionText;
        if (descriptionChanged && DescriptionText.HasRichFormatting(_originalDescriptionHtml) &&
            !await dialogs.ConfirmAsync(Texts.DescriptionLosesFormattingTitle, Texts.EventDescriptionLosesFormatting, Texts.SaveAnyway, Texts.Cancel))
        {
            return;
        }

        var save = new EventSave
        {
            Title = Title.Trim(),
            Description = descriptionChanged ? DescriptionText.ToHtml(Description) : _originalDescriptionHtml,
            StartDateTime = ToUtc(StartDate, StartTime),
            EndDateTime = ToUtc(EndDate, EndTime),
            ResponseDeadline = HasDeadline ? ToUtc(DeadlineDate, DeadlineTime) : null,
            MaxAttendees = ParseMaxAttendees(),
            LocationName = string.IsNullOrWhiteSpace(LocationName) ? null : LocationName.Trim(),
            Latitude = Latitude,
            Longitude = Longitude,
            RequiredRoles = Roles.Where(r => r.IsSelected).Select(r => r.Name).ToList(),
            // The creator too, so removing every co-organiser still reaches the API (like the SPA).
            OrganiserIds = new[] { _creatorId }.Concat(Organisers.Select(o => o.UserId)).OfType<string>().Distinct().ToList(),
            PollId = _pollId,
            Repeat = IsNew && Repeats ? Repeat : null,
            RepeatUntil = IsNew && Repeats ? DateOnly.FromDateTime(RepeatUntil) : null,
        };

        IsSaving = true;
        try
        {
            if (_id is { } id)
            {
                await api.UpdateEventAsync(id, save, CancellationToken.None);
                _saved = true;
                await dialogs.ToastAsync(Texts.EventSaved);
                await navigator.CloseAsync();
            }
            else
            {
                var created = await api.CreateEventAsync(save, CancellationToken.None);
                _saved = true;
                await dialogs.ToastAsync(created.CreatedCount is > 1 and var count ? Texts.EventsCreated(count) : Texts.EventSaved);
                await navigator.CloseAsync();
                await navigator.OpenAsync($"events/{created.Id}");
            }
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            // The API's validation message (ProblemDetails detail), in Dutch.
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Saving event {Id} was refused: {Message}", _id, ex.Message);
            }
            await dialogs.AlertAsync(Texts.Error, string.IsNullOrWhiteSpace(ex.Message) ? Texts.EventSaveFailed : ex.Message);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Saving event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.EventSaveFailed);
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>The first problem with the form, like the API's validator; null when it can be saved.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            return Texts.EventTitleRequired;
        }
        if (string.IsNullOrWhiteSpace(Description))
        {
            return Texts.EventDescriptionRequired;
        }
        var start = StartDate.Date + StartTime;
        var end = EndDate.Date + EndTime;
        if (end < start)
        {
            return Texts.EventEndBeforeStart;
        }
        if (HasDeadline && DeadlineDate.Date + DeadlineTime > end)
        {
            return Texts.EventDeadlineAfterEnd;
        }
        if (MaxAttendees.Trim().Length > 0 && ParseMaxAttendees() is null)
        {
            return Texts.EventMaxAttendeesInvalid;
        }
        if (IsNew && Repeats && (RepeatUntil.Date < RepeatMinimumDate || RepeatUntil.Date > RepeatMaximumDate))
        {
            return Texts.EventRepeatUntilInvalid;
        }
        return null;
    }

    private int? ParseMaxAttendees() =>
        int.TryParse(MaxAttendees.Trim(), System.Globalization.NumberStyles.None, Display.Dutch, out var max) && max > 0 ? max : null;

    /// <summary>A local date and time (the phone's time zone) as UTC; a time skipped by summer time moves an hour on.</summary>
    public static DateTime ToUtc(DateTime date, TimeSpan timeOfDay)
    {
        var local = DateTime.SpecifyKind(date.Date + timeOfDay, DateTimeKind.Unspecified);
        if (Display.TimeZone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }
        return TimeZoneInfo.ConvertTimeToUtc(local, Display.TimeZone);
    }

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
