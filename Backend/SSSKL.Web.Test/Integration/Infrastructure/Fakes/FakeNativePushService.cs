using System.Collections.Concurrent;
using SSSKL.Contracts.Services;

namespace SSSKL.Web.Test.Integration.Infrastructure.Fakes;

/// <summary>Records app pushes (FCM/APNs) instead of sending them.</summary>
public sealed class FakeNativePushService : INativePushService
{
    private readonly ConcurrentQueue<SentPush> _sent = new();

    public IReadOnlyCollection<SentPush> Sent => _sent.ToArray();

    public Task SendNotificationAsync(string userId, string title, string message, string? url = null)
    {
        _sent.Enqueue(new SentPush(userId, title, message, url));
        return Task.CompletedTask;
    }
}
