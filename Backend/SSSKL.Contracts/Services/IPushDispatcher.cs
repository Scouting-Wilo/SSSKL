namespace SSSKL.Contracts.Services;

/// <summary>
/// Sends a push (web push and the app) to users. The API queues it and sends it after the response
/// (<c>Web/Services/BackgroundPushDispatcher</c>), because the push services answer in hundreds of milliseconds per
/// user; the test environments send it straight away.
/// </summary>
public interface IPushDispatcher
{
    Task DispatchAsync(IReadOnlyCollection<string> userIds, string title, string message, string? linkUri);
}
