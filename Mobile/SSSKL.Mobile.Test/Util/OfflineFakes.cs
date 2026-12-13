using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Orders;

namespace SSSKL.Mobile.Test.Util;

internal sealed class InMemoryOfflineOrderStore : IOfflineOrderStore
{
    public Dictionary<string, List<QueuedOrder>> Queues { get; } = [];
    public PosSnapshot? Snapshot { get; set; }

    public Task<IReadOnlyList<QueuedOrder>> LoadQueueAsync(string userId) =>
        Task.FromResult<IReadOnlyList<QueuedOrder>>(Queues.TryGetValue(userId, out var list) ? [.. list] : []);

    public Task SaveQueueAsync(string userId, IReadOnlyList<QueuedOrder> orders)
    {
        Queues[userId] = [.. orders];
        return Task.CompletedTask;
    }

    public Task<PosSnapshot?> LoadSnapshotAsync() => Task.FromResult(Snapshot);

    public Task SaveSnapshotAsync(PosSnapshot snapshot)
    {
        Snapshot = snapshot;
        return Task.CompletedTask;
    }

    public Task ClearSnapshotAsync()
    {
        Snapshot = null;
        return Task.CompletedTask;
    }
}

internal sealed class FakeNetworkStatus : INetworkStatus
{
    private bool _isOnline = true;

    public bool IsOnline
    {
        get => _isOnline;
        set
        {
            _isOnline = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? Changed;
}
