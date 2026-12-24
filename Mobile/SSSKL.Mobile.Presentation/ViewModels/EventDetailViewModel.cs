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
using SSSKL.Mobile.Core.Widgets;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>
/// One event (SPA events/{id}): image, times, location (a map, the maps app and directions), description, "Ben je erbij?",
/// organisers, attendees and comments. Organisers (the creator and co-organisers) and admins can change the
/// image or edit it in the native form (events/{id}/edit); only the creator and admins can delete it.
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
    HomeWidgetUpdater homeWidget,
    ILogger<EventDetailViewModel> logger) : ObservableObject
{
    /// <summary>Event images above this size are rejected client-side, like profile pictures.</summary>
    public const int MaxImageBytes = 5 * 1024 * 1024;

    /// <summary>Photos for the event's photo grid; the API re-encodes them (at most 2048 px), so this only bounds the upload.</summary>
    public const int MaxPhotoBytes = 15 * 1024 * 1024;

    private Guid _id;
    private Uri? _mapsUrl;
    private Uri? _directionsUrl;
    private MapPlace? _place;

    public CommentsViewModel Comments => comments;
    public ObservableCollection<MemberRow> Organisers { get; } = [];
    public ObservableCollection<MemberRow> Accepted { get; } = [];
    public ObservableCollection<MemberRow> Declined { get; } = [];
    public ObservableCollection<MemberRow> Maybe { get; } = [];
    public ObservableCollection<BringItemRow> BringItems { get; } = [];
    public ObservableCollection<EventPhotoRow> Photos { get; } = [];

    /// <summary>Members and admins who may see the event add photos (kiosks and review accounts only look).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPhotos), nameof(ShowsPhotosHint), nameof(PhotosFull), nameof(PhotoCountText))]
    [NotifyCanExecuteChangedFor(nameof(AddPhotoCommand))]
    public partial bool CanUploadPhotos { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PhotosFull), nameof(PhotoCountText))]
    [NotifyCanExecuteChangedFor(nameof(AddPhotoCommand))]
    public partial int MaxPhotos { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPhotos), nameof(ShowsPhotosHint), nameof(PhotosFull), nameof(PhotoCountText))]
    [NotifyCanExecuteChangedFor(nameof(AddPhotoCommand))]
    public partial bool HasPhotos { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddPhotoCommand))]
    public partial bool IsUploadingPhoto { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DownloadPhotosCommand))]
    public partial bool IsDownloadingPhotos { get; set; }

    /// <summary>"Alle foto's downloaden": worth it from two photos on.</summary>
    public bool CanDownloadPhotos => Photos.Count > 1;
    private bool CanStartDownload() => CanDownloadPhotos && !IsDownloadingPhotos;

    public bool ShowsPhotos => HasPhotos || CanUploadPhotos;
    public bool ShowsPhotosHint => CanUploadPhotos && !HasPhotos;
    public bool PhotosFull => MaxPhotos > 0 && Photos.Count >= MaxPhotos;
    public string PhotoCountText => HasPhotos && MaxPhotos > 0 ? Texts.EventPhotosCount(Photos.Count, MaxPhotos) : "";
    private bool CanAddPhoto() => CanUploadPhotos && !PhotosFull && !IsUploadingPhoto;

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

    /// <summary><see cref="EventAnswer"/>: yes, maybe, no; null without an answer.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAccepted), nameof(IsDeclined), nameof(IsMaybe), nameof(HasAnswer), nameof(NoteChanged))]
    [NotifyCanExecuteChangedFor(nameof(RsvpCommand))]
    public partial string? UserAnswer { get; set; }

    /// <summary>The note being typed with the answer.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoteChanged))]
    public partial string Note { get; set; } = "";

    private string _savedNote = "";

    [ObservableProperty]
    public partial string MaybeText { get; set; } = "";

    [ObservableProperty]
    public partial bool HasMaybe { get; set; }

    /// <summary>Organisers and admins add and remove bring-list items.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBringList), nameof(ShowsBringListHint))]
    public partial bool CanManageBringList { get; set; }

    [ObservableProperty]
    public partial string NewBringItem { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsBringList), nameof(ShowsBringListHint))]
    public partial bool HasBringItems { get; set; }

    public bool ShowsBringList => CanRsvp && (HasBringItems || CanManageBringList);
    public bool ShowsBringListHint => CanManageBringList && !HasBringItems;
    public bool IsMaybe => UserAnswer == EventAnswer.Maybe;
    public bool HasAnswer => UserAnswer is not null;
    public bool NoteChanged => HasAnswer && Note.Trim() != _savedNote;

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
    [NotifyPropertyChangedFor(nameof(ShowsRsvpNoRole), nameof(ShowsBringList))]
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
    public bool IsAccepted => UserAnswer == EventAnswer.Yes;
    public bool IsDeclined => UserAnswer == EventAnswer.No;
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
            var bringTask = FetchBringListAsync();
            var photosTask = FetchPhotosAsync();
            var item = await api.GetEventAsync(_id);
            Apply(item, me);
            HasLoaded = true;
            await commentsTask;
            // After Apply: who may claim follows CanRsvp.
            var bring = await bringTask;
            ApplyBringList(bring.Items, bring.CanManage);
            ApplyPhotos(await photosTask);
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
    private bool CanRespond(string? answer) =>
        !IsResponding && !ResponsesClosed && (ToAnswer(answer) != EventAnswer.Yes || !IsFull || IsAccepted);

    /// <summary>yes, maybe, no; also the v1 values Accepted and Declined.</summary>
    private static string? ToAnswer(string? value) => value switch
    {
        EventResponse.Accepted or EventAnswer.Yes => EventAnswer.Yes,
        EventResponse.Declined or EventAnswer.No => EventAnswer.No,
        EventAnswer.Maybe or "Maybe" => EventAnswer.Maybe,
        _ => null,
    };

    /// <summary>Ja, Misschien or Nee, sent with the note.</summary>
    [RelayCommand(CanExecute = nameof(CanRespond))]
    private Task RsvpAsync(string answer) => AnswerAsync(ToAnswer(answer) ?? EventAnswer.No, noteOnly: false);

    /// <summary>Saves a changed note with the current answer.</summary>
    [RelayCommand]
    private Task SaveNoteAsync() => UserAnswer is { } answer ? AnswerAsync(answer, noteOnly: true) : Task.CompletedTask;

    private async Task AnswerAsync(string answer, bool noteOnly)
    {
        IsResponding = true;
        try
        {
            var note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim();
            var updated = await api.AnswerEventAsync(_id, answer, note);
            // The home-screen widget shows the next event you said yes to. Logs its own failures.
            _ = homeWidget.RefreshEventsAsync();
            await dialogs.ToastAsync(noteOnly ? Texts.AnswerNoteSaved : answer switch
            {
                EventAnswer.Yes => Texts.RsvpAccepted,
                EventAnswer.Maybe => Texts.RsvpMaybe,
                _ => Texts.RsvpDeclined,
            });
            Apply(updated, currentUser.User);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            // Full, or past the deadline, since the page loaded: show the current state.
            logger.LogInformation("Responding to event {Id} was refused: full or closed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.RsvpNotPossible);
            await ReloadQuietlyAsync();
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.BadRequest && !string.IsNullOrWhiteSpace(ex.Message))
        {
            await dialogs.AlertAsync(Texts.Error, ex.Message);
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

    private async Task LoadBringListAsync()
    {
        var list = await FetchBringListAsync();
        ApplyBringList(list.Items, list.CanManage);
    }

    private async Task<EventBringList> FetchBringListAsync()
    {
        try
        {
            return await api.GetBringListAsync(_id) ?? new EventBringList();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // An older API without the list, or a hiccup: the page works without it.
            logger.LogInformation(ex, "Loading the bring list of event {Id} failed", _id);
            return new EventBringList();
        }
    }

    private void ApplyBringList(IEnumerable<EventBringItem> items, bool canManage)
    {
        var me = currentUser.User?.Id;
        BringItems.Clear();
        foreach (var item in items)
        {
            BringItems.Add(BringItemRow.From(item, me, canManage, canAct: CanRsvp));
        }
        CanManageBringList = canManage;
        HasBringItems = BringItems.Count > 0;
    }

    [RelayCommand]
    private async Task AddBringItemAsync()
    {
        var name = NewBringItem.Trim();
        if (name.Length == 0) return;
        try
        {
            var item = await api.AddBringItemAsync(_id, name);
            BringItems.Add(BringItemRow.From(item, currentUser.User?.Id, CanManageBringList, CanRsvp));
            HasBringItems = true;
            NewBringItem = "";
        }
        catch (ApiException ex) when (ex.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict && !string.IsNullOrWhiteSpace(ex.Message))
        {
            await dialogs.AlertAsync(Texts.Error, ex.Message);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Adding to the bring list of event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.BringListFailed);
        }
    }

    /// <summary>Claims an open item, or frees your own (organisers: anyone's).</summary>
    [RelayCommand]
    private async Task ToggleBringItemAsync(BringItemRow row)
    {
        try
        {
            var updated = await api.ClaimBringItemAsync(_id, row.Id, claim: !row.IsClaimed);
            var index = BringItems.IndexOf(row);
            if (index >= 0)
            {
                BringItems[index] = BringItemRow.From(updated, currentUser.User?.Id, CanManageBringList, CanRsvp);
            }
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            await dialogs.AlertAsync(Texts.Error, Texts.BringListTaken);
            await LoadBringListAsync();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Claiming on the bring list of event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.BringListFailed);
        }
    }

    [RelayCommand]
    private async Task RemoveBringItemAsync(BringItemRow row)
    {
        try
        {
            await api.DeleteBringItemAsync(_id, row.Id);
            BringItems.Remove(row);
            HasBringItems = BringItems.Count > 0;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Removing from the bring list of event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.BringListFailed);
        }
    }

    private async Task<EventPhotoList> FetchPhotosAsync()
    {
        try
        {
            return await api.GetEventPhotosAsync(_id) ?? new EventPhotoList();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // An older API without photos, or a hiccup: the page works without them.
            logger.LogInformation(ex, "Loading the photos of event {Id} failed", _id);
            return new EventPhotoList();
        }
    }

    private void ApplyPhotos(EventPhotoList list)
    {
        Photos.Clear();
        foreach (var photo in list.Items)
        {
            Photos.Add(ToRow(photo));
        }
        MaxPhotos = list.MaxPhotos;
        CanUploadPhotos = list.CanUpload;
        PhotosChanged();
    }

    private EventPhotoRow ToRow(EventPhoto photo) => new(
        photo.Id,
        endpoints.ResolveApiUrl(photo.ThumbnailUrl) ?? photo.ThumbnailUrl,
        endpoints.ResolveApiUrl(photo.ImageUrl) ?? photo.ImageUrl,
        Texts.EventPhotoAlt(photo.UploadedByName),
        Texts.EventPhotoBy(photo.UploadedByName, Display.FriendlyDateTime(photo.CreatedOn, time.GetUtcNow().UtcDateTime)),
        photo.CanDelete);

    private void PhotosChanged()
    {
        HasPhotos = Photos.Count > 0;
        OnPropertyChanged(nameof(PhotosFull));
        OnPropertyChanged(nameof(PhotoCountText));
        AddPhotoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanDownloadPhotos));
        DownloadPhotosCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Picks a photo and adds it to the event's photos.</summary>
    [RelayCommand(CanExecute = nameof(CanAddPhoto))]
    private async Task AddPhotoAsync()
    {
        PickedPhoto? picked;
        try
        {
            picked = await photoPicker.PickAsync();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Permission or decoding errors from the platform picker (Presentation can't name MAUI's exception types).
            logger.LogWarning(ex, "Picking an event photo failed");
            await dialogs.AlertAsync(Texts.Error, Texts.EventPhotoFailed);
            return;
        }
        if (picked is null)
        {
            return;
        }
        if (picked.Content.Length > MaxPhotoBytes)
        {
            await dialogs.AlertAsync(Texts.Error, Texts.EventPhotoTooLarge);
            return;
        }

        IsUploadingPhoto = true;
        try
        {
            var photo = await api.AddEventPhotoAsync(_id,
                new Base64FileUpload(picked.FileName, picked.ContentType, Convert.ToBase64String(picked.Content)));
            Photos.Add(ToRow(photo));
            PhotosChanged();
            await dialogs.ToastAsync(Texts.EventPhotoAdded);
        }
        catch (ApiException ex) when (ex.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict && !string.IsNullOrWhiteSpace(ex.Message))
        {
            // The API's Dutch reason: the event is full, or the file isn't a usable picture.
            await dialogs.AlertAsync(Texts.Error, ex.Message);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Adding a photo to event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.EventPhotoFailed);
        }
        finally
        {
            IsUploadingPhoto = false;
        }
    }

    /// <summary>Every photo as one zip (the API streams it), offered in the share sheet to save or send on.</summary>
    [RelayCommand(CanExecute = nameof(CanStartDownload))]
    private async Task DownloadPhotosAsync()
    {
        IsDownloadingPhotos = true;
        try
        {
            await share.ShareFileAsync(Texts.EventPhotosDownload, Texts.EventPhotosArchiveName(SafeFileName(Title)), "application/zip",
                destination => api.DownloadEventPhotosAsync(_id, destination));
        }
        catch (Exception ex) when (IsExpected(ex) || ex is IOException)
        {
            logger.LogWarning(ex, "Downloading the photos of event {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.EventPhotosDownloadFailed);
        }
        finally
        {
            IsDownloadingPhotos = false;
        }
    }

    /// <summary>The event's title without characters file systems refuse, at most 60 long (like the API's zip name).</summary>
    internal static string SafeFileName(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return "";
        }
        var chars = title.Select(c => char.IsControl(c) || "\\/:*?\"<>|".Contains(c) ? ' ' : c).ToArray();
        var cleaned = string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');
        return cleaned.Length > 60 ? cleaned[..60].TrimEnd('.', ' ') : cleaned;
    }

    /// <summary>A tapped thumbnail: view it full size (the phone's browser), or remove it when allowed.</summary>
    [RelayCommand]
    private async Task OpenPhotoAsync(EventPhotoRow row)
    {
        var choice = await dialogs.ActionSheetAsync(row.Caption, Texts.Cancel, row.CanDelete ? Texts.EventPhotoDelete : null, Texts.EventPhotoView);
        if (choice == Texts.EventPhotoView)
        {
            await launcher.OpenAsync(new Uri(row.ImageUrl));
        }
        else if (choice == Texts.EventPhotoDelete && row.CanDelete)
        {
            await DeletePhotoAsync(row);
        }
    }

    private async Task DeletePhotoAsync(EventPhotoRow row)
    {
        if (!await dialogs.ConfirmAsync(Texts.EventPhotoDelete, Texts.EventPhotoDeleteConfirm, Texts.Delete, Texts.Cancel))
        {
            return;
        }
        try
        {
            await api.DeleteEventPhotoAsync(_id, row.Id);
            Photos.Remove(row);
            PhotosChanged();
            await dialogs.ToastAsync(Texts.EventPhotoDeleted);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // Someone else removed it first.
            Photos.Remove(row);
            PhotosChanged();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Removing photo {Photo} of event {Id} failed", row.Id, _id);
            await dialogs.AlertAsync(Texts.Error, Texts.EventPhotoDeleteFailed);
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
        if (_place is { } place && await maps.OpenAsync(place, directions))
        {
            return;
        }
        if (fallback is not null)
        {
            await launcher.OpenAsync(fallback);
        }
    }

    [RelayCommand]
    private Task ShareAsync() => share.ShareAsync(Title, Texts.ShareEventText(Title), endpoints.WebUrl($"share/events/{_id}"));

    [RelayCommand]
    private Task EditAsync() => navigator.OpenAsync($"events/{_id}/edit");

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
        // Older APIs have no userAnswer: read it from the v1 response.
        UserAnswer = item.UserAnswer ?? ToAnswer(item.UserResponse);
        _savedNote = item.UserNote ?? "";
        Note = _savedNote;
        OnPropertyChanged(nameof(NoteChanged));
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
        Fill(Maybe, item.MaybeUsers, me?.Id);
        MaybeText = $"{Texts.AnswerMaybe} ({item.MaybeUsers.Count})";
        HasMaybe = item.MaybeUsers.Count > 0;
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
            rows.Add(new MemberRow(member.UserId, member.UserName, endpoints.ResolveApiUrl(member.ProfilePictureUrl), "",
                IsSelf: member.UserId == me, Subtitle: string.IsNullOrWhiteSpace(member.Note) ? null : member.Note));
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

/// <summary>A row on the "wie neemt wat mee" list, with what the user can do with it.</summary>
public sealed record BringItemRow(Guid Id, string Name, string Status, bool IsClaimed, bool IsMine, string? ActionText, bool CanRemove)
{
    public bool HasAction => ActionText is not null;
    public string RemoveText => Texts.BringListRemove(Name);

    public static BringItemRow From(EventBringItem item, string? me, bool canManage, bool canAct)
    {
        var mine = item.ClaimedBy is { } by && by.UserId == me;
        var status = item.ClaimedBy is not { } claimer ? Texts.BringListOpen
            : mine ? Texts.BringListByMe
            : Texts.BringListBy(claimer.UserName);
        var action = !canAct ? null
            : item.ClaimedBy is null ? Texts.BringListClaim
            : mine ? Texts.BringListUnclaim
            : canManage ? Texts.BringListFree
            : null;
        return new BringItemRow(item.Id, item.Name, status, item.ClaimedBy is not null, mine, action, canManage);
    }
}

/// <summary>A thumbnail in the event's photo grid (URLs already resolved against the API).</summary>
public sealed record EventPhotoRow(Guid Id, string ThumbnailUrl, string ImageUrl, string AltText, string Caption, bool CanDelete);
