using SSSKL.Application.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.LiveDisplay;

/// <summary>Stores an uploaded meme: re-encoded like event images, uploaded to blob storage, then saved.</summary>
internal static class MemeStore
{
    /// <summary>Re-encodes and uploads the image and saves it as a meme; the blob is deleted again if saving fails.</summary>
    /// <exception cref="ArgumentException">The file isn't an image the server can read (Dutch message for the user).</exception>
    public static async Task<LiveDisplayMeme> AddAsync(
        ILiveDisplayMemeRepository repository,
        IBlobStorageAgent blobStorageAgent,
        Stream content,
        string? contentType,
        CancellationToken cancellationToken)
    {
        var normalized = ContentTypeToExtensionMapper.NormalizeContentType(contentType)
                         ?? throw new ArgumentException(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(normalized))
            throw new ArgumentException(WebImage.HeicMessage);

        // Metadata stripped, orientation applied, at most 2048 px on the long side, JPEG (animations keep their first frame).
        await using var jpeg = await WebImage.ReencodeAsync(content, cancellationToken);
        var blobItem = await blobStorageAgent.UploadFileToBlobAsync(
            $"meme-{Guid.NewGuid()}.{WebImage.Extension}", WebImage.ContentType, jpeg);

        var meme = LiveDisplayMeme.ToLiveDisplayMeme(blobItem);
        try
        {
            await repository.Create(meme);
        }
        catch
        {
            // Don't leave an orphaned blob behind.
            await blobStorageAgent.DeleteFileToBlobAsync(blobItem.FileName);
            throw;
        }

        return meme;
    }
}
