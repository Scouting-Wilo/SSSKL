using System.Net;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Orders;

namespace SSSKL.Mobile.Core.Orders;

/// <summary>What happened to one attempt to send a queued order.</summary>
public enum QueuedOrderResult
{
    /// <summary>The API placed it (now or with an earlier attempt): it left the queue.</summary>
    Sent,
    /// <summary>The API refused it (a 4xx): it stays in the queue as failed, with the API's message.</summary>
    Refused,
    /// <summary>No answer, or a server error: it stays and is tried again later.</summary>
    Retry,
    /// <summary>The session is gone (401): it stays until the user signs in again.</summary>
    SignInRequired,
}

/// <summary>
/// The Kassa's queue of orders that couldn't be sent for lack of a connection, per user and kept on the device
/// (<see cref="IOfflineOrderStore"/>). Sends them in order, each with its own Idempotency-Key every time, so the
/// API never charges one twice: when the connection returns (<see cref="INetworkStatus"/>), when the app starts or
/// resumes, and on a timer that waits longer after every failed attempt (<see cref="OrderQueuePolicy.RetryDelays"/>).
/// A definitive answer ends the retries: placed → removed (and the saldo refreshed); refused (4xx) → kept as failed
/// with the API's message, never dropped silently; 401 → kept until the next sign-in. Orders older than
/// <see cref="OrderQueuePolicy.MaxAutomaticAge"/> are only sent by hand. Singleton; <see cref="Changed"/> may be
/// raised on any thread.
/// </summary>
public sealed class OrderQueue
{
    private readonly ISssklApi _api;
    private readonly IOfflineOrderStore _store;
    private readonly INetworkStatus _network;
    private readonly CurrentUserService _currentUser;
    private readonly TimeProvider _time;
    private readonly ILogger<OrderQueue> _logger;

    /// <summary>One send (a pass over the queue, a retry, a delete) at a time.</summary>
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    /// <summary>One file write at a time, in order.</summary>
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private readonly Lock _lock = new();
    private List<QueuedOrder> _items = [];
    private string? _userId;
    /// <summary>Bumped when the user changes, so work for the previous user is dropped.</summary>
    private int _generation;
    /// <summary>Failed automatic attempts in a row; each one waits longer before the next.</summary>
    private int _attempt;
    private ITimer? _retryTimer;
    /// <summary>A pass was asked for while one was running: the running one goes round again.</summary>
    private volatile bool _sendAgain;
    private volatile bool _waitingForSignIn;
    private volatile bool _isSending;

    public OrderQueue(ISssklApi api, IOfflineOrderStore store, INetworkStatus network, CurrentUserService currentUser,
        TimeProvider time, ILogger<OrderQueue> logger)
    {
        _api = api;
        _store = store;
        _network = network;
        _currentUser = currentUser;
        _time = time;
        _logger = logger;
        _network.Changed += OnNetworkChanged;
    }

    /// <summary>The queue or its state changed. May be raised on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>The current user's queued orders, oldest first.</summary>
    public IReadOnlyList<QueuedOrder> Items
    {
        get
        {
            lock (_lock)
            {
                return [.. _items];
            }
        }
    }

    /// <summary>The user whose queue is loaded, or null (signed out, or not loaded yet).</summary>
    public string? UserId
    {
        get
        {
            lock (_lock)
            {
                return _userId;
            }
        }
    }

    /// <summary>The API answered 401: nothing is sent until the user signs in again.</summary>
    public bool IsWaitingForSignIn => _waitingForSignIn;

    public bool IsSending => _isSending;

    public DateTimeOffset Now => _time.GetUtcNow();

    /// <summary>
    /// True for a failure where the order may never have reached the API: no connection, or no answer in time.
    /// Such an order goes in the queue; an answer from the API (also a 5xx) doesn't.
    /// </summary>
    public static bool IsConnectionFailure(Exception exception) =>
        exception is HttpRequestException or TaskCanceledException;

    /// <summary>
    /// Loads the user's queue (after sign-in, or when the Kassa knows who is signed in) and sends what waited.
    /// Does nothing when it is already loaded.
    /// </summary>
    public async Task UseUserAsync(string userId)
    {
        int generation;
        lock (_lock)
        {
            if (_userId == userId)
            {
                return;
            }
            _userId = userId;
            _items = [];
            _attempt = 0;
            _waitingForSignIn = false;
            generation = ++_generation;
        }
        StopRetryTimer();

        IReadOnlyList<QueuedOrder> stored;
        try
        {
            stored = await _store.LoadQueueAsync(userId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _logger.LogError(ex, "Loading the order queue failed");
            stored = [];
        }

        lock (_lock)
        {
            if (generation != _generation)
            {
                return;
            }
            // Orders queued while it was loading come after the stored ones.
            _items = [.. stored, .. _items.Where(o => stored.All(s => s.Key != o.Key))];
        }
        RaiseChanged();
        _ = SendPendingAsync();
    }

    /// <summary>Signed out: forgets the loaded queue (it stays on the device for that user's next sign-in).</summary>
    public void Unload()
    {
        lock (_lock)
        {
            _userId = null;
            _items = [];
            _attempt = 0;
            _waitingForSignIn = false;
            _generation++;
        }
        StopRetryTimer();
        RaiseChanged();
    }

    /// <summary>Adds an order that couldn't be sent. False when no user's queue is loaded.</summary>
    public async Task<bool> EnqueueAsync(QueuedOrder order)
    {
        string userId;
        IReadOnlyList<QueuedOrder> items;
        lock (_lock)
        {
            if (_userId is null)
            {
                return false;
            }
            userId = _userId;
            _items.Add(order);
            items = [.. _items];
        }
        await SaveAsync(userId, items);
        RaiseChanged();
        ScheduleRetry();
        return true;
    }

    /// <summary>
    /// Sends the waiting orders in order and returns how many were placed. Stops at the first one that gets no answer
    /// (and tries again later) or a 401. Automatic attempts skip the queue while the device is offline or the session
    /// is gone; <paramref name="manual"/> (someone tapped "Nu versturen") tries anyway.
    /// </summary>
    public async Task<int> SendPendingAsync(bool manual = false)
    {
        if (!await _sendGate.WaitAsync(0))
        {
            // Someone is sending: they go round again for this request.
            _sendAgain = true;
            return 0;
        }
        var sent = 0;
        try
        {
            StopRetryTimer();
            if (manual)
            {
                _attempt = 0;
                _waitingForSignIn = false;
            }
            do
            {
                _sendAgain = false;
                sent += await SendPassAsync(manual);
            }
            while (_sendAgain);
        }
        finally
        {
            _isSending = false;
            _sendGate.Release();
        }
        RaiseChanged();
        if (sent > 0)
        {
            await RefreshSaldoAsync();
        }
        return sent;
    }

    /// <summary>
    /// Sends one order now, by hand: a refused one again, or one that is too old to go automatically (whoever retries
    /// checked it wasn't booked yet). Same key as before.
    /// </summary>
    public async Task<QueuedOrderResult?> RetryAsync(string key)
    {
        await _sendGate.WaitAsync();
        QueuedOrderResult? result = null;
        try
        {
            QueuedOrder? order;
            int generation;
            lock (_lock)
            {
                order = _items.FirstOrDefault(o => o.Key == key);
                generation = _generation;
            }
            if (order is null)
            {
                return null;
            }
            _waitingForSignIn = false;
            _isSending = true;
            RaiseChanged();
            result = await SendAndApplyAsync(order with { FailureMessage = null }, generation);
        }
        finally
        {
            _isSending = false;
            _sendGate.Release();
        }
        RaiseChanged();
        if (result == QueuedOrderResult.Sent)
        {
            await RefreshSaldoAsync();
        }
        else if (result == QueuedOrderResult.Retry)
        {
            ScheduleRetry();
        }
        return result;
    }

    /// <summary>Removes an order from the queue without sending it (after the user confirmed).</summary>
    public async Task RemoveAsync(string key)
    {
        // Not while it is being sent: wait for that attempt's answer.
        await _sendGate.WaitAsync();
        try
        {
            await ReplaceAsync(key, null, _generation);
        }
        finally
        {
            _sendGate.Release();
        }
        RaiseChanged();
    }

    private async Task<int> SendPassAsync(bool manual)
    {
        int generation;
        lock (_lock)
        {
            generation = _generation;
        }
        if (!manual && (_waitingForSignIn || !_network.IsOnline))
        {
            // Offline: the network's Changed event (or the timer, in case it doesn't come) starts the next pass.
            ScheduleRetry();
            return 0;
        }

        var sent = 0;
        var tried = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            QueuedOrder? next;
            lock (_lock)
            {
                if (generation != _generation)
                {
                    return sent;
                }
                var now = Now;
                next = _items.FirstOrDefault(o => OrderQueuePolicy.IsPending(o, now) && !tried.Contains(o.Key));
            }
            if (next is null)
            {
                return sent;
            }
            tried.Add(next.Key);
            if (!_isSending)
            {
                _isSending = true;
                RaiseChanged();
            }

            switch (await SendAndApplyAsync(next, generation))
            {
                case QueuedOrderResult.Sent:
                    sent++;
                    _attempt = 0;
                    break;
                case QueuedOrderResult.Refused:
                    // The next one may still go through (a refusal is about this order only).
                    break;
                case QueuedOrderResult.SignInRequired:
                    _waitingForSignIn = true;
                    return sent;
                default:
                    // Keep the order: the ones behind it wait for it.
                    _attempt++;
                    ScheduleRetry();
                    return sent;
            }
        }
    }

    /// <summary>Sends one order and updates the queue with the answer.</summary>
    private async Task<QueuedOrderResult> SendAndApplyAsync(QueuedOrder order, int generation)
    {
        try
        {
            await _api.SubmitOrderAsync(order.Order, order.Key, CancellationToken.None);
            _logger.LogInformation("Sent a queued order from {CreatedAt}", order.CreatedAt);
            await ReplaceAsync(order.Key, null, generation);
            return QueuedOrderResult.Sent;
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            _logger.LogWarning("A queued order waits for sign-in");
            return QueuedOrderResult.SignInRequired;
        }
        catch (ApiException ex) when (IsRefusal(ex.StatusCode))
        {
            _logger.LogWarning(ex, "The API refused a queued order ({Status})", (int)ex.StatusCode);
            await ReplaceAsync(order.Key, order with { FailureMessage = ex.Message }, generation);
            return QueuedOrderResult.Refused;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or OperationCanceledException)
        {
            _logger.LogInformation(ex, "Sending a queued order failed; trying again later");
            return QueuedOrderResult.Retry;
        }
    }

    /// <summary>A definitive "no" for this order. 408 (timeout) and 429 (too many requests) are worth another try.</summary>
    private static bool IsRefusal(HttpStatusCode status) =>
        (int)status is >= 400 and < 500 && status is not (HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);

    /// <summary>Replaces (or with null removes) the order with this key, and saves the queue.</summary>
    private async Task ReplaceAsync(string key, QueuedOrder? replacement, int generation)
    {
        string userId;
        IReadOnlyList<QueuedOrder> items;
        lock (_lock)
        {
            if (generation != _generation || _userId is null)
            {
                return;
            }
            var index = _items.FindIndex(o => o.Key == key);
            if (index < 0)
            {
                return;
            }
            if (replacement is null)
            {
                _items.RemoveAt(index);
            }
            else
            {
                _items[index] = replacement;
            }
            userId = _userId;
            items = [.. _items];
        }
        await SaveAsync(userId, items);
        RaiseChanged();
    }

    private async Task SaveAsync(string userId, IReadOnlyList<QueuedOrder> items)
    {
        await _saveGate.WaitAsync();
        try
        {
            await _store.SaveQueueAsync(userId, items);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The queue stays in memory; it is written again with the next change.
            _logger.LogError(ex, "Saving the order queue failed");
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private async Task RefreshSaldoAsync()
    {
        try
        {
            await _currentUser.RefreshAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            _logger.LogWarning(ex, "Refreshing the current user after sending queued orders failed");
        }
        RaiseChanged();
    }

    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        if (!_network.IsOnline)
        {
            return;
        }
        _attempt = 0;
        _ = SendPendingAsync();
    }

    /// <summary>Plans the next automatic pass, when there is something to send.</summary>
    private void ScheduleRetry()
    {
        bool hasPending;
        lock (_lock)
        {
            var now = Now;
            hasPending = _userId is not null && _items.Any(o => OrderQueuePolicy.IsPending(o, now));
        }
        if (!hasPending || _waitingForSignIn)
        {
            return;
        }
        // The first wait after a failure (or a new order) is the shortest.
        var delay = OrderQueuePolicy.RetryDelay(Math.Max(0, _attempt - 1));
        lock (_lock)
        {
            _retryTimer?.Dispose();
            _retryTimer = _time.CreateTimer(_ => _ = SendPendingAsync(), null, delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void StopRetryTimer()
    {
        lock (_lock)
        {
            _retryTimer?.Dispose();
            _retryTimer = null;
        }
    }

    private void RaiseChanged()
    {
        try
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
        // Subscribers are UI code: log what they throw so it can't break sending, but let fatal errors through.
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException or AccessViolationException))
        {
            _logger.LogError(ex, "An order queue subscriber failed");
        }
    }
}
