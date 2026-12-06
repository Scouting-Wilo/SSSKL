using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Auth;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Core.Push;

/// <summary>
/// Keeps the API's copy of this device's push token in step with the signed-in user: registers it after
/// sign-in and on every start (tokens rotate), re-registers a rotated token, and removes it on sign-out.
/// Failures are logged; push is never worth an error message. Singleton.
/// </summary>
public sealed class PushRegistration
{
    internal const string TokenKey = "push.token";
    private static readonly TimeSpan UnregisterTimeout = TimeSpan.FromSeconds(5);

    private readonly IPushPlatform _platform;
    private readonly ISssklApi _api;
    private readonly AuthSession _session;
    private readonly ISettingsStore _settings;
    private readonly ILogger<PushRegistration> _logger;

    public PushRegistration(IPushPlatform platform, ISssklApi api, AuthSession session, ISettingsStore settings, ILogger<PushRegistration> logger)
    {
        _platform = platform;
        _api = api;
        _session = session;
        _settings = settings;
        _logger = logger;
        _platform.TokenChanged += async (_, token) => await OnTokenChangedAsync(token);
    }

    public bool IsAvailable => _platform.IsAvailable;

    /// <summary>Whether the system lets the app show notifications (false when this build has no push).</summary>
    public async Task<bool> AreNotificationsAllowedAsync() => _platform.IsAvailable && await _platform.AreNotificationsAllowedAsync();

    public void OpenSystemSettings() => _platform.OpenSystemSettings();

    /// <summary>Asks for permission if needed and registers the token. Call when signed in.</summary>
    public async Task RegisterAsync(CancellationToken cancellationToken = default)
    {
        if (!_platform.IsAvailable)
        {
            return;
        }
        try
        {
            var token = await _platform.RegisterAsync(cancellationToken);
            if (string.IsNullOrEmpty(token))
            {
                return;
            }
            await SendAsync(token, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Registering for push failed");
        }
    }

    /// <summary>Removes this device's token from the API. Call before the session's tokens are cleared.</summary>
    public async Task UnregisterAsync()
    {
        var token = _settings.Get(TokenKey);
        _settings.Remove(TokenKey);
        if (string.IsNullOrEmpty(token) || !await _session.IsSignedInAsync())
        {
            return;
        }
        try
        {
            // Signing out must not wait long for a slow network; a stale token only moves at the next sign-in.
            using var timeout = new CancellationTokenSource(UnregisterTimeout);
            await _api.UnregisterDeviceAsync(token, timeout.Token);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or OperationCanceledException)
        {
            _logger.LogWarning(ex, "Unregistering the push token failed");
        }
    }

    private async Task OnTokenChangedAsync(string token)
    {
        try
        {
            if (await _session.IsSignedInAsync())
            {
                await SendAsync(token, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Registering a new push token failed");
        }
    }

    private async Task SendAsync(string token, CancellationToken cancellationToken)
    {
        await _api.RegisterDeviceAsync(new DeviceRegistration(token, _platform.Platform), cancellationToken);
        _settings.Set(TokenKey, token);
    }
}
