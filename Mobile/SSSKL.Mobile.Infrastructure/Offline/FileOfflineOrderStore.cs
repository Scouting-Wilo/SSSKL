using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SSSKL.Mobile.Core.Orders;
using SSSKL.Mobile.Domain.Orders;
using SSSKL.Mobile.Infrastructure.Serialization;

namespace SSSKL.Mobile.Infrastructure.Offline;

/// <summary>
/// Keeps the Kassa's offline data as JSON files in <paramref name="directory"/> (the app's data folder): one queue
/// file per user and one snapshot of the Kassa's data. Writes go to a temporary file first, so a crash mid-write
/// never leaves half a queue.
/// </summary>
public sealed class FileOfflineOrderStore(string directory) : IOfflineOrderStore
{
    private const string SnapshotFile = "pos-snapshot.json";

    public async Task<IReadOnlyList<QueuedOrder>> LoadQueueAsync(string userId) =>
        await ReadAsync(QueueFile(userId), ApiJsonContext.Default.ListQueuedOrder) ?? [];

    public Task SaveQueueAsync(string userId, IReadOnlyList<QueuedOrder> orders)
    {
        var path = QueueFile(userId);
        if (orders.Count == 0)
        {
            DeleteIfExists(path);
            return Task.CompletedTask;
        }
        return WriteAsync(path, orders.ToList(), ApiJsonContext.Default.ListQueuedOrder);
    }

    public Task<PosSnapshot?> LoadSnapshotAsync() => ReadAsync(Path.Combine(directory, SnapshotFile), ApiJsonContext.Default.PosSnapshot);

    public Task SaveSnapshotAsync(PosSnapshot snapshot) =>
        WriteAsync(Path.Combine(directory, SnapshotFile), snapshot, ApiJsonContext.Default.PosSnapshot);

    public Task ClearSnapshotAsync()
    {
        DeleteIfExists(Path.Combine(directory, SnapshotFile));
        return Task.CompletedTask;
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>User ids are GUIDs; anything else is reduced to safe file name characters.</summary>
    private string QueueFile(string userId)
    {
        var safe = new string(userId.Where(c => char.IsAsciiLetterOrDigit(c) || c == '-').ToArray());
        return Path.Combine(directory, $"order-queue-{(safe.Length == 0 ? "unknown" : safe)}.json");
    }

    private static async Task<T?> ReadAsync<T>(string path, JsonTypeInfo<T> type) where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync(stream, type);
    }

    private async Task WriteAsync<T>(string path, T value, JsonTypeInfo<T> type)
    {
        Directory.CreateDirectory(directory);
        var temp = path + ".tmp";
        await using (var stream = File.Create(temp))
        {
            await JsonSerializer.SerializeAsync(stream, value, type);
        }
        File.Move(temp, path, overwrite: true);
    }
}
