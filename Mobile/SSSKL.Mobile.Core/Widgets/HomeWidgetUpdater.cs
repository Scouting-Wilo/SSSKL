using System.ComponentModel;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Core.Widgets;

/// <summary>
/// Keeps the home-screen widget's snapshot in step with the app: writes the saldo whenever the current user is
/// refreshed (<see cref="CurrentUserService"/>, e.g. after an order), looks up the next event you said yes to at most
/// every <see cref="EventsMaxAge"/> (and after an RSVP, <see cref="RefreshEventsAsync"/>), and clears the snapshot on
/// sign-out. Never throws: the widget is never worth an error. Singleton; listens from construction on.
/// </summary>
public sealed class HomeWidgetUpdater
{
    /// <summary>How long a looked-up next event is used before a user refresh looks again.</summary>
    public static readonly TimeSpan EventsMaxAge = TimeSpan.FromMinutes(15);

    /// <summary>Upcoming events scanned for the next one you said yes to (the API sorts them by start).</summary>
    public const int EventsToScan = 20;

    private readonly ISssklApi _api;
    private readonly CurrentUserService _currentUser;
    private readonly IHomeWidget _widget;
    private readonly TimeProvider _time;
    private readonly ILogger<HomeWidgetUpdater> _logger;
    private readonly Lock _lock = new();

    /// <summary>The user the next event below belongs to (null: not looked up yet).</summary>
    private string? _eventsUserId;
    private HomeWidgetEvent? _nextEvent;
    /// <summary>When the last look-up started (UTC); a refresh within <see cref="EventsMaxAge"/> doesn't look again.</summary>
    private DateTime _eventsRequestedUtc = DateTime.MinValue;

    public HomeWidgetUpdater(ISssklApi api, CurrentUserService currentUser, IHomeWidget widget, TimeProvider time, ILogger<HomeWidgetUpdater> logger)
    {
        _api = api;
        _currentUser = currentUser;
        _widget = widget;
        _time = time;
        _logger = logger;
        _currentUser.Refreshed += (_, user) => OnUserRefreshed(user);
        _currentUser.PropertyChanged += OnCurrentUserChanged;
    }

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    /// <summary>Signed out (the user is cleared): clear the widget.</summary>
    private void OnCurrentUserChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CurrentUserService.User) && _currentUser.User is null)
        {
            Clear();
        }
    }

    private void OnUserRefreshed(CurrentUser user)
    {
        bool lookUp;
        lock (_lock)
        {
            if (_eventsUserId is not null && _eventsUserId != user.Id)
            {
                // Someone else signed in: never show the previous member's event.
                _eventsUserId = null;
                _nextEvent = null;
                _eventsRequestedUtc = DateTime.MinValue;
            }
            lookUp = _eventsUserId is null || UtcNow - _eventsRequestedUtc >= EventsMaxAge;
        }
        Write(user);
        if (lookUp)
        {
            _ = RefreshEventsAsync();
        }
    }

    /// <summary>
    /// Looks up the next event the signed-in member said yes to and writes the snapshot. Call after an RSVP; the
    /// app also calls it on start and resume. Does nothing when signed out; logs failures.
    /// </summary>
    public async Task RefreshEventsAsync(CancellationToken cancellationToken = default)
    {
        if (_currentUser.User is not { } user)
        {
            return;
        }
        lock (_lock)
        {
            _eventsRequestedUtc = UtcNow;
        }
        Page<EventItem> page;
        try
        {
            page = await _api.GetEventsAsync(0, EventsToScan, futureOnly: true, cancellationToken);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            _logger.LogWarning(ex, "Loading the events for the home-screen widget failed");
            return;
        }

        var next = NextEvent(page?.Items ?? [], UtcNow);
        lock (_lock)
        {
            // Signed out, or someone else signed in, while the events loaded: this result is not theirs.
            if (_currentUser.User?.Id != user.Id)
            {
                return;
            }
            _eventsUserId = user.Id;
            _nextEvent = next;
        }
        if (_currentUser.User is { } current)
        {
            Write(current);
        }
    }

    /// <summary>Removes the snapshot (signed out). Also called when the current user is cleared.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _eventsUserId = null;
            _nextEvent = null;
            _eventsRequestedUtc = DateTime.MinValue;
        }
        try
        {
            _widget.Clear();
        }
        catch (InvalidOperationException ex)
        {
            // IHomeWidget reports platform failures as InvalidOperationException.
            _logger.LogWarning(ex, "Clearing the home-screen widget failed");
        }
    }

    /// <summary>The first event you said yes to that hasn't ended yet, by start; null when there is none.</summary>
    public static HomeWidgetEvent? NextEvent(IEnumerable<EventItem> events, DateTime nowUtc) => events
        .Where(e => e.UserResponse == EventResponse.Accepted && HomeWidgetSnapshot.AsUtc(e.EndDateTime) >= nowUtc)
        .OrderBy(e => HomeWidgetSnapshot.AsUtc(e.StartDateTime))
        .Select(e => new HomeWidgetEvent(e.Id, e.Title, HomeWidgetSnapshot.AsUtc(e.StartDateTime), HomeWidgetSnapshot.AsUtc(e.EndDateTime)))
        .FirstOrDefault();

    private void Write(CurrentUser user)
    {
        HomeWidgetEvent? next;
        lock (_lock)
        {
            next = _eventsUserId == user.Id ? _nextEvent : null;
        }
        try
        {
            _widget.Save(new HomeWidgetSnapshot(user.Saldo, UtcNow, next));
        }
        catch (InvalidOperationException ex)
        {
            // Runs inside CurrentUserService's property setter: a widget failure (IHomeWidget reports platform
            // failures as InvalidOperationException) must not fail the user refresh.
            _logger.LogWarning(ex, "Updating the home-screen widget failed");
        }
    }
}
