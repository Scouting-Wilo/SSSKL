using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// One event (SPA events/{id}): image, times, location (a map, the maps app and directions), description, "Ben je erbij?",
/// organisers, attendees and comments. Organisers (the creator and co-organisers) and admins can change the
/// image or edit it in the SPA's form (events/{id}/edit) in the WebView; only the creator and admins can delete it.
/// </summary>
public sealed partial class EventDetailViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    IPhotoPicker photoPicker,
    IShareService share,
    IExternalLauncher launcher,
    IMapsApp maps,
    AppEndpoints endpoints,
    TimeProvider time,
    CommentsViewModel comments,
    ILogger<EventDetailViewModel> logger) : ObservableObject
{
    /// <summary>Event images above this size are rejected client-side, like profile pictures.</summary>
    public const int MaxImageBytes = 5 * 1024 * 1024;

    private Guid _id;
    private Uri? _mapsUrl;
    private Uri? _directionsUrl;
    private MapPlace? _place;

    public CommentsViewModel Comments => comments;
    public ObservableCollection<MemberRow> Organisers { get; } = [];
    public ObservableCollection<MemberRow> Accepted { get; } = [];
    public ObservableCollection<MemberRow> Declined { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImage))]
    public partial string? ImageUrl { get; set; }

    [ObservableProperty]
    public partial string StartText { get; set; } = "";

    [ObservableProperty]
    public partial string EndText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation), nameof(MapDescription))]
    public partial string? LocationName { get; set; }

    [ObservableProperty]
    public partial bool CanOpenMaps { get; set; }

    /// <summary>The place the page's map shows: the event's coordinates, null without them or without maps.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMap))]
    public partial MapPlace? Place { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRequiredRoles))]
    public partial string? RequiredRolesText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDescription))]
    public partial string? DescriptionHtml { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAccepted), nameof(IsDeclined))]
    [NotifyCanExecuteChangedFor(nameof(RsvpCommand))]
    public partial string? UserResponse { get; set; }

    /// <summary>The deadline has passed: nobody can respond or change their response.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RsvpCommand))]
    public partial bool ResponsesClosed { get; set; }

    /// <summary>The event is full: only declining is possible (and accepting again for who already accepted).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RsvpCommand))]
    public partial bool IsFull { get; set; }

    /// <summary>"3 van 10 plekken bezet", or null without a limit.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCapacity))]
    public partial string? CapacityText { get; set; }

    /// <summary>"Aanmelden kan tot …" or "Aanmelden is gesloten"; null without a deadline.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDeadline))]
    public partial string? DeadlineText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsRsvpNoRole))]
    public partial bool CanRsvp { get; set; }

    [ObservableProperty]
    public partial bool CanEdit { get; set; }

    [ObservableProperty]
    public partial bool CanDelete { get; set; }

    [ObservableProperty]
    public partial bool IsPast { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RsvpCommand))]
    public partial bool IsResponding { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string AttendeesText { get; set; } = "";

    [ObservableProperty]
    public partial string DeclinedText { get; set; } = "";

    [ObservableProperty]
    public partial bool HasNoAttendees { get; set; }

    [ObservableProperty]
    public partial bool HasDeclined { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFound), nameof(ShowsRsvpNoRole))]
    public partial bool HasLoaded { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFound))]
    public partial bool IsNotFound { get; set; }

    public bool HasImage => ImageUrl is not null;
    public bool HasCapacity => CapacityText is not null;
    public bool HasDeadline => DeadlineText is not null;
    public bool HasLocation => LocationName is not null;
    public bool ShowsMap => Place is not null;
    public string MapDescription => Texts.MapOf(LocationName);
    public bool HasRequiredRoles => RequiredRolesText is not null;
    public bool HasDescription => DescriptionHtml is not null;
    public bool IsAccepted => UserResponse == EventResponse.Accepted;
    public bool IsDeclined => UserResponse == EventResponse.Declined;
    public bool IsFound => HasLoaded && !IsNotFound;
    public bool ShowsRsvpNoRole => IsFound && !CanRsvp;

    public void Initialize(Guid id)
    {
        _id = id;
        comments.Initialize(id, ReactionTarget.Event);
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var me = currentUser.User ?? await currentUser.RefreshAsync();
            var commentsTask = comments.LoadAsync();
            var item = await api.GetEventAsync(_id);
            Apply(item, me);
            HasLoaded = true;
            await commentsTask;
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            IsNotFound = true;
            HasLoaded = true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Loading event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.LoadFailed);
        }
        finally
        {
            IsLoading = false;
            IsRefreshing = false;
        }
    }

    /// <summary>Like the API: nothing after the deadline, and no new acceptances when full.</summary>
    private bool CanRespond(string? status) =>
        !IsResponding && !ResponsesClosed && (status != EventResponse.Accepted || !IsFull || IsAccepted);

    [RelayCommand(CanExecute = nameof(CanRespond))]
    private async Task RsvpAsync(string status)
    {
        IsResponding = true;
        try
        {
            await api.RespondToEventAsync(_id, status);
            await dialogs.ToastAsync(status == EventResponse.Accepted ? Texts.RsvpAccepted : Texts.RsvpDeclined);
            Apply(await api.GetEventAsync(_id), currentUser.User);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            // Full, or past the deadline, since the page loaded: show the current state.
            logger.LogInformation("Responding to event {Id} was refused: full or closed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.RsvpNotPossible);
            await ReloadQuietlyAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Responding to event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.RsvpFailed);
        }
        finally
        {
            IsResponding = false;
        }
    }

    private async Task ReloadQuietlyAsync()
    {
        try
        {
            Apply(await api.GetEventAsync(_id), currentUser.User);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Reloading event {Id} failed", _id);
        }
    }

    /// <summary>Opens the event's .ics file: the phone offers to add it to the calendar.</summary>
    [RelayCommand]
    private Task AddToCalendarAsync() =>
        launcher.OpenAsync(new Uri(endpoints.ResolveApiUrl($"/api/v1/Events/{_id}/calendar")!));

    /// <summary>The place in the phone's maps app; Google Maps in the browser without coordinates or a maps app.</summary>
    [RelayCommand]
    private Task OpenMapsAsync() => OpenPlaceAsync(directions: false, _mapsUrl);

    /// <summary>Directions to the place in the phone's maps app, or in Google Maps.</summary>
    [RelayCommand]
    private Task DirectionsAsync() => OpenPlaceAsync(directions: true, _directionsUrl);

    private async Task OpenPlaceAsync(bool directions, Uri? fallback)
    {
        if (_place is { } place)
        {
            try
            {
                if (await maps.OpenAsync(place, directions))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                // The platform maps API (Presentation can't name MAUI's exception types): use the browser instead.
                logger.LogWarning(ex, "Opening event {Id} in the maps app failed", _id);
            }
        }
        if (fallback is not null)
        {
            await launcher.OpenAsync(fallback);
        }
    }

    [RelayCommand]
    private Task ShareAsync() => share.ShareAsync(Title, Texts.ShareEventText(Title), endpoints.WebUrl($"events/{_id}"));

    [RelayCommand]
    private Task EditAsync() => navigator.OpenWebAsync($"events/{_id}/edit");

    [RelayCommand]
    private async Task ChangeImageAsync()
    {
        PickedPhoto? photo;
        try
        {
            photo = await photoPicker.PickAsync();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            // Permission or decoding errors from the platform picker (Presentation can't name MAUI's exception types).
            logger.LogWarning(ex, "Picking an event image failed");
            await dialogs.AlertAsync(Texts.Error, Texts.ImageUpdateFailed);
            return;
        }
        if (photo is null)
        {
            return;
        }
        if (photo.Content.Length > MaxImageBytes)
        {
            await dialogs.AlertAsync(Texts.Error, Texts.ImageUpdateFailed);
            return;
        }

        IsBusy = true;
        try
        {
            await api.UpdateEventImageAsync(_id, new Base64FileUpload(photo.FileName, photo.ContentType, Convert.ToBase64String(photo.Content)));
            await dialogs.ToastAsync(Texts.ImageUpdated);
            var item = await api.GetEventAsync(_id);
            Apply(item, currentUser.User);
            // Same URL after a new upload: bust the image cache.
            if (ImageUrl is not null)
            {
                ImageUrl = $"{ImageUrl}{(ImageUrl.Contains('?') ? '&' : '?')}v={time.GetUtcNow().Ticks}";
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Uploading the image of event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.ImageUpdateFailed);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (!await dialogs.ConfirmAsync(Texts.DeleteEvent, Texts.ConfirmDeleteEvent, Texts.Delete, Texts.Cancel))
        {
            return;
        }
        IsBusy = true;
        try
        {
            await api.DeleteEventAsync(_id);
            await dialogs.ToastAsync(Texts.EventDeleted);
            await navigator.CloseAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Deleting event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.DeleteFailed);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task OpenMemberAsync(MemberRow member) =>
        member.UserId is null ? Task.CompletedTask : navigator.OpenAsync(NativeRoutes.UserProfilePath(member.UserId));

    private void Apply(EventItem item, CurrentUser? me)
    {
        Title = item.Title;
        ImageUrl = endpoints.ResolveApiUrl(item.ImageUrl);
        StartText = LongDate(item.StartDateTime);
        EndText = LongDate(item.EndDateTime);
        IsPast = EventTime.IsPast(item.EndDateTime, time.GetUtcNow().UtcDateTime);
        LocationName = string.IsNullOrWhiteSpace(item.LocationName) ? null : item.LocationName;
        _mapsUrl = MapsUrl(item);
        _directionsUrl = DirectionsUrl(item);
        CanOpenMaps = _mapsUrl is not null;
        _place = PlaceOf(item);
        // A record: an unchanged place is equal, so a reload doesn't notify and redraw the map.
        Place = maps.CanShowMap ? _place : null;
        RequiredRolesText = item.RequiredRoles.Count == 0 ? null : string.Join(", ", item.RequiredRoles);
        DescriptionHtml = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description;
        UserResponse = item.UserResponse;
        ResponsesClosed = item.ResponsesClosed;
        IsFull = item.IsFull;
        CapacityText = item.MaxAttendees is { } max ? Texts.SpotsTaken(item.AcceptedUsers.Count, max) : null;
        DeadlineText = item.ResponseDeadline is not { } deadline ? null
            : item.ResponsesClosed ? Texts.ResponsesClosed
            : Texts.RespondBefore(LongDate(deadline));

        var isAdmin = me?.IsInRole(RoleNames.Admin) ?? false;
        var isMember = isAdmin || (me?.IsInRole(RoleNames.User) ?? false);
        // Like the SPA, plus the API's own rule: only members (User, Admin) can respond, edit or delete.
        CanRsvp = isMember && (isAdmin || item.RequiredRoles.Count == 0 || item.RequiredRoles.Any(r => me!.IsInRole(r)));
        var organisers = OrganisersOf(item);
        var isCreator = me is not null && item.CreatorId == me.Id;
        CanEdit = isMember && (isAdmin || isCreator || organisers.Any(o => o.UserId == me?.Id));
        CanDelete = isMember && (isAdmin || isCreator);

        Fill(Organisers, organisers, me?.Id);
        Fill(Accepted, item.AcceptedUsers, me?.Id);
        Fill(Declined, item.DeclinedUsers, me?.Id);
        AttendeesText = $"{Texts.Attendees} ({item.AcceptedUsers.Count})";
        DeclinedText = $"{Texts.Declined} ({item.DeclinedUsers.Count})";
        HasNoAttendees = item.AcceptedUsers.Count == 0;
        HasDeclined = item.DeclinedUsers.Count > 0;
    }

    /// <summary>The API's organisers, or the creator alone from an API without them.</summary>
    private static IReadOnlyList<EventMember> OrganisersOf(EventItem item) =>
        item.Organisers.Count > 0 ? item.Organisers : [new EventMember(item.CreatorId, item.CreatorName, item.CreatorProfilePictureUrl)];

    private void Fill(ObservableCollection<MemberRow> rows, IReadOnlyList<EventMember> members, string? me)
    {
        rows.Clear();
        foreach (var member in members)
        {
            rows.Add(new MemberRow(member.UserId, member.UserName, endpoints.ResolveApiUrl(member.ProfilePictureUrl), "", IsSelf: member.UserId == me));
        }
    }

    /// <summary>"woensdag 11 november 2026, 20:00", like the SPA.</summary>
    private static string LongDate(DateTime utc) => Display.ToLocal(utc).ToString("dddd d MMMM yyyy, HH:mm", Display.Dutch);

    /// <summary>Google Maps at the coordinates (like the SPA), or a search for the location's name.</summary>
    public static Uri? MapsUrl(EventItem item)
    {
        if (Coordinate(item.Latitude) is { } lat && Coordinate(item.Longitude) is { } lng)
        {
            return new Uri($"https://www.google.com/maps/search/?api=1&query={Format(lat)},{Format(lng)}");
        }
        return string.IsNullOrWhiteSpace(item.LocationName)
            ? null
            : new Uri($"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(item.LocationName)}");
    }

    /// <summary>Google Maps directions to the coordinates (like the SPA), or to the location's name.</summary>
    public static Uri? DirectionsUrl(EventItem item)
    {
        if (PlaceOf(item) is { } place)
        {
            return new Uri($"https://www.google.com/maps/dir/?api=1&destination={Format(place.Latitude)}%2C{Format(place.Longitude)}");
        }
        return string.IsNullOrWhiteSpace(item.LocationName)
            ? null
            : new Uri($"https://www.google.com/maps/dir/?api=1&destination={Uri.EscapeDataString(item.LocationName)}");
    }

    /// <summary>
    /// The event's coordinates, scaled back into range and rounded to six decimals (about 10 cm, which drops the
    /// scaling's floating-point noise), with its location's name; null without valid ones.
    /// </summary>
    public static MapPlace? PlaceOf(EventItem item) =>
        Coordinate(item.Latitude) is { } lat && Coordinate(item.Longitude) is { } lng && Math.Abs(lat) <= 90
            ? new MapPlace(Math.Round(lat, 6), Math.Round(lng, 6), string.IsNullOrWhiteSpace(item.LocationName) ? null : item.LocationName)
            : null;

    /// <summary>Six decimals (about 10 cm), which also drops the floating-point noise of the scaling below.</summary>
    private static string Format(double coordinate) => coordinate.ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>
    /// Like the SPA's sanitizeCoordinate: coordinates mangled by locale issues (a lost decimal point) are
    /// scaled back into range.
    /// </summary>
    private static double? Coordinate(double? value)
    {
        if (value is not { } coordinate || double.IsNaN(coordinate))
        {
            return null;
        }
        while (Math.Abs(coordinate) > 180)
        {
            coordinate /= 10;
        }
        return coordinate;
    }

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
