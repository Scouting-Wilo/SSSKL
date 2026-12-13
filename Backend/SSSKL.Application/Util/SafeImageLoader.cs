using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;

namespace SSSKL.Application.Util;

/// <summary>
/// Loads untrusted images with a pixel budget. A small, highly compressed file can declare huge
/// dimensions and exhaust memory when decoded, so the header is read first and oversized images are rejected.
/// </summary>
public static class SafeImageLoader
{
    // Roughly 8000x5000; larger than any phone camera, far below what would threaten the App Service plan
    public const long MaxPixels = 40_000_000;

    /// <summary>Loads an image after checking that its size stays within <see cref="MaxPixels"/>.</summary>
    /// <exception cref="InvalidImageContentException">The image is larger than <see cref="MaxPixels"/>.</exception>
    /// <exception cref="UnknownImageFormatException">The data is not a supported image.</exception>
    public static Task<Image> LoadAsync(Stream stream, CancellationToken cancellationToken = default) =>
        LoadAsync(stream, new DecoderOptions { MaxFrames = 1 }, cancellationToken);

    /// <summary>Like <see cref="LoadAsync(Stream, CancellationToken)"/>, with the given decoder options.</summary>
    public static async Task<Image> LoadAsync(Stream stream, DecoderOptions options, CancellationToken cancellationToken = default)
    {
        // Only a stream that can't seek is copied; the copy is disposed once the image has been decoded.
        await using var buffer = stream.CanSeek ? null : new MemoryStream();
        var seekable = stream;
        if (buffer is not null)
        {
            await stream.CopyToAsync(buffer, cancellationToken);
            buffer.Position = 0;
            seekable = buffer;
        }

        var start = seekable.Position;
        var info = await Image.IdentifyAsync(seekable, cancellationToken);
        if ((long)info.Width * info.Height > MaxPixels)
        {
            throw new InvalidImageContentException($"Image of {info.Width}x{info.Height} exceeds the {MaxPixels} pixel limit");
        }

        seekable.Position = start;
        return await Image.LoadAsync(options, seekable, cancellationToken);
    }
}
