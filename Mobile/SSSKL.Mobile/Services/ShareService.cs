
using SSSKL.Mobile.Core.Services;

namespace SSSKL.Mobile.Services;

public sealed class ShareService : IShareService
{
    public Task ShareAsync(string title, string text, Uri url) =>
        MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = title,
            Text = text,
            Uri = url.ToString()
        }));

    public async Task ShareFileAsync(string title, string fileName, string contentType, Func<Stream, Task> write)
    {
        var folder = Path.Combine(FileSystem.CacheDirectory, "share");
        Directory.CreateDirectory(folder);
        // Only the newest shared file is kept: the share sheet has finished with older ones.
        foreach (var old in Directory.EnumerateFiles(folder))
        {
            File.Delete(old);
        }
        var path = Path.Combine(folder, fileName);
        await using (var file = File.Create(path))
        {
            await write(file);
        }
        await MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = title,
            File = new ShareFile(path, contentType)
        }));
    }
}

public sealed class ClipboardService : IClipboardService
{
    public Task SetTextAsync(string text) => MainThread.InvokeOnMainThreadAsync(() => Clipboard.Default.SetTextAsync(text));
}

public sealed class ExternalLauncher : IExternalLauncher
{
    public Task OpenAsync(Uri url) => MainThread.InvokeOnMainThreadAsync(() => Launcher.Default.TryOpenAsync(url));
}
