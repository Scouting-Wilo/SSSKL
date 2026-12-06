namespace SSSKL.Mobile.Core.Push;

/// <summary>
/// Pushes reaching the app: a tap on one (with its link) and one arriving while the app is open. The platform
/// code reports them here; the navigator opens links and refreshes the badge. Singleton.
/// A tap that arrives before anyone listens (the app was started by it) is kept until <see cref="TakePendingOpen"/>.
/// </summary>
public sealed class PushEvents
{
    private readonly Lock _lock = new();
    private string? _pendingOpen;
    private EventHandler<string>? _opened;

    /// <summary>A push with a link was tapped. Subscribing hands over a tap that was waiting.</summary>
    public event EventHandler<string>? Opened
    {
        add { lock (_lock) _opened += value; }
        remove { lock (_lock) _opened -= value; }
    }

    /// <summary>A push arrived while the app was in the foreground.</summary>
    public event EventHandler? Received;

    public void ReportOpened(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }
        EventHandler<string>? handler;
        lock (_lock)
        {
            handler = _opened;
            // Kept also when someone listens: the shell may not be up yet (cold start, signed out).
            _pendingOpen = url;
        }
        handler?.Invoke(this, url);
    }

    public void ReportReceived() => Received?.Invoke(this, EventArgs.Empty);

    /// <summary>The last tapped link that hasn't been opened yet, or null; clears it.</summary>
    public string? TakePendingOpen()
    {
        lock (_lock)
        {
            var url = _pendingOpen;
            _pendingOpen = null;
            return url;
        }
    }
}
