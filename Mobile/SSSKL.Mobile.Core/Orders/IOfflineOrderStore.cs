using SSSKL.Mobile.Domain.Orders;

namespace SSSKL.Mobile.Core.Orders;

/// <summary>Keeps the Kassa's offline data on the device (files in the app's data folder in the app).</summary>
public interface IOfflineOrderStore
{
    /// <summary>The user's queued orders, oldest first; empty when there are none.</summary>
    Task<IReadOnlyList<QueuedOrder>> LoadQueueAsync(string userId);

    /// <summary>Replaces the user's queued orders (an empty list removes them).</summary>
    Task SaveQueueAsync(string userId, IReadOnlyList<QueuedOrder> orders);

    /// <summary>The Kassa's data as last loaded, or null.</summary>
    Task<PosSnapshot?> LoadSnapshotAsync();

    Task SaveSnapshotAsync(PosSnapshot snapshot);

    /// <summary>Forgets the Kassa's data (sign-out: it holds the user and everyone's names).</summary>
    Task ClearSnapshotAsync();
}
