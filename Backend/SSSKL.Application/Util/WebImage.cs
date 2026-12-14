using SkiaSharp;

namespace SSSKL.Application.Util;

/// <summary>
/// Re-encodes an uploaded photo for the web (event images, which are public through the share page): applies
/// the EXIF orientation, converts it to sRGB, drops all metadata (EXIF incl. GPS, XMP, IPTC, ICC), downscales it
/// to at most <see cref="MaxLongSide"/> pixels on the long side (never upscales) and saves it as a JPEG.
/// The server can't decode HEIC/HEIF, so those are refused like any other undecodable file.
/// </summary>
public static class WebImage
{
    public const int MaxLongSide = 2048;
    public const int JpegQuality = 85;
    public const string ContentType = "image/jpeg";
    public const string Extension = "jpg";

    /// <summary>Shown to the user when a file can't be used.</summary>
    public const string UnreadableMessage =
        "Deze afbeelding kan niet worden gelezen. Kies een JPEG-, PNG- of WebP-afbeelding.";

    /// <summary>Shown to the user for HEIC/HEIF photos (iPhone), which the server can't read.</summary>
    public const string HeicMessage =
        "HEIC-foto's worden niet ondersteund. Kies een JPEG-, PNG- of WebP-afbeelding, of zet de foto eerst om naar JPEG.";

    /// <summary>True for content types the server can't decode (HEIC/HEIF).</summary>
    public static bool IsHeic(string? contentType) =>
        contentType != null &&
        (contentType.Equals("image/heic", StringComparison.OrdinalIgnoreCase) ||
         contentType.Equals("image/heif", StringComparison.OrdinalIgnoreCase));

    /// <summary>The re-encoded JPEG, positioned at the start.</summary>
    /// <exception cref="ArgumentException">The data isn't an image the server can decode, or it is too large.</exception>
    public static Task<MemoryStream> ReencodeAsync(Stream input, CancellationToken cancellationToken = default) =>
        ReencodeAsync(input, image =>
        {
            var longSide = Math.Max(image.Width, image.Height);
            if (longSide <= MaxLongSide) return null;
            var scale = (double)MaxLongSide / longSide;
            var size = new SKSizeI(
                Math.Max(1, (int)Math.Round(image.Width * scale)),
                Math.Max(1, (int)Math.Round(image.Height * scale)));
            return Scale(image, new SKRectI(0, 0, image.Width, image.Height), size);
        }, cancellationToken);

    /// <summary>
    /// Like <see cref="ReencodeAsync(Stream, CancellationToken)"/>, but crops the centre square and scales it to
    /// <paramref name="size"/> x <paramref name="size"/> pixels (never upscales: a smaller photo stays its own size).
    /// For product pictures on the POS tiles.
    /// </summary>
    public static Task<MemoryStream> ReencodeSquareAsync(Stream input, int size, CancellationToken cancellationToken = default) =>
        ReencodeAsync(input, image =>
        {
            var side = Math.Min(size, Math.Min(image.Width, image.Height));
            return CoverCrop(image, side, side);
        }, cancellationToken);

    private static async Task<MemoryStream> ReencodeAsync(Stream input, Func<SKBitmap, SKBitmap?> resize,
        CancellationToken cancellationToken)
    {
        SKBitmap image;
        try
        {
            image = await SafeImageLoader.LoadAsync(input, cancellationToken);
        }
        catch (UnreadableImageException ex)
        {
            throw new ArgumentException(UnreadableMessage, ex);
        }

        using (image)
        {
            using var resized = resize(image);
            return EncodeJpeg(resized ?? image, JpegQuality);
        }
    }

    /// <summary>
    /// Crops the centre of <paramref name="source"/> to the aspect ratio of <paramref name="width"/> x
    /// <paramref name="height"/> and scales it (up or down) to exactly that size.
    /// </summary>
    public static SKBitmap CoverCrop(SKBitmap source, int width, int height)
    {
        var targetRatio = (double)width / height;
        var sourceRatio = (double)source.Width / source.Height;
        SKRectI crop;
        if (sourceRatio > targetRatio)
        {
            var cropWidth = Math.Max(1, (int)Math.Round(source.Height * targetRatio));
            var left = (source.Width - cropWidth) / 2;
            crop = new SKRectI(left, 0, left + cropWidth, source.Height);
        }
        else
        {
            var cropHeight = Math.Max(1, (int)Math.Round(source.Width / targetRatio));
            var top = (source.Height - cropHeight) / 2;
            crop = new SKRectI(0, top, source.Width, top + cropHeight);
        }
        return Scale(source, crop, new SKSizeI(width, height));
    }

    /// <summary>
    /// Scales the <paramref name="crop"/> part of <paramref name="source"/> to <paramref name="size"/>. Large
    /// reductions are halved step by step first, so a 4000 px photo doesn't alias on its way down to 512 px.
    /// </summary>
    public static SKBitmap Scale(SKBitmap source, SKRectI crop, SKSizeI size)
    {
        // The halved steps in between; never the caller's source, which the caller disposes.
        SKBitmap? intermediate = null;
        try
        {
            var currentRect = crop;
            while (currentRect.Width >= size.Width * 2 && currentRect.Height >= size.Height * 2)
            {
                var half = Draw(intermediate ?? source, currentRect,
                    new SKSizeI(currentRect.Width / 2, currentRect.Height / 2), new SKSamplingOptions(SKFilterMode.Linear));
                var previous = intermediate;
                intermediate = half;
                previous?.Dispose();
                currentRect = new SKRectI(0, 0, half.Width, half.Height);
            }

            return Draw(intermediate ?? source, currentRect, size, new SKSamplingOptions(SKCubicResampler.Mitchell));
        }
        finally
        {
            intermediate?.Dispose();
        }
    }

    private static SKBitmap Draw(SKBitmap source, SKRectI from, SKSizeI size, SKSamplingOptions sampling)
    {
        SKBitmap? result = new SKBitmap(new SKImageInfo(size.Width, size.Height, source.ColorType, source.AlphaType, source.ColorSpace));
        try
        {
            using (var canvas = new SKCanvas(result))
            using (var image = SKImage.FromBitmap(source))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawImage(image, from, new SKRect(0, 0, size.Width, size.Height), sampling, null);
            }

            var drawn = result;
            result = null; // handed to the caller
            return drawn;
        }
        finally
        {
            result?.Dispose();
        }
    }

    /// <summary>
    /// Encodes <paramref name="image"/> as a JPEG with no metadata at all (no EXIF, XMP, IPTC or ICC profile; the
    /// pixels are sRGB already). JPEG has no alpha: transparent areas (PNG, WebP) become white instead of black.
    /// </summary>
    public static MemoryStream EncodeJpeg(SKBitmap image, int quality)
    {
        using var flat = Untagged(image, SKColors.White);
        using var pixmap = flat.PeekPixels();
        using var data = pixmap.Encode(new SKJpegEncoderOptions(quality, SKJpegEncoderDownsample.Downsample420, SKJpegEncoderAlphaOption.Ignore))
                         ?? throw new InvalidOperationException("Encoding the JPEG failed");
        var output = new MemoryStream();
        data.SaveTo(output);
        output.Position = 0;
        return output;
    }

    /// <summary>Encodes <paramref name="image"/> as a PNG without metadata or colour profile chunks.</summary>
    public static MemoryStream EncodePng(SKBitmap image)
    {
        using var untagged = Untagged(image, null);
        using var pixmap = untagged.PeekPixels();
        using var data = pixmap.Encode(SKPngEncoderOptions.Default)
                         ?? throw new InvalidOperationException("Encoding the PNG failed");
        var output = new MemoryStream();
        data.SaveTo(output);
        output.Position = 0;
        return output;
    }

    // A copy without a colour space, so the encoders write no ICC profile; optionally flattened onto a background.
    private static SKBitmap Untagged(SKBitmap image, SKColor? background)
    {
        var info = new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888,
            background is null ? SKAlphaType.Unpremul : SKAlphaType.Opaque, null);
        var result = new SKBitmap(info);
        using var canvas = new SKCanvas(result);
        canvas.Clear(background ?? SKColors.Transparent);
        using var source = SKImage.FromBitmap(image);
        // Both sides are treated as sRGB; drawing an sRGB image onto an untagged canvas copies the pixels unchanged.
        canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), null);
        return result;
    }
}
