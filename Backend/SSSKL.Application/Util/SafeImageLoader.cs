using SkiaSharp;

namespace SSSKL.Application.Util;

/// <summary>
/// Decodes untrusted images with a pixel budget. A small, highly compressed file can declare huge
/// dimensions and exhaust memory when decoded, so the header is read first and oversized images are rejected.
/// Only the first frame is decoded, colours are converted to sRGB and the EXIF orientation is applied, so the
/// bitmap holds the picture as it is seen.
/// </summary>
public static class SafeImageLoader
{
    // Roughly 8000x5000; larger than any phone camera, far below what would threaten the App Service plan
    public const long MaxPixels = 40_000_000;

    /// <summary>Decodes an image after checking that its size stays within <see cref="MaxPixels"/>.</summary>
    /// <exception cref="UnreadableImageException">The data is not a supported image, or it is too large.</exception>
    public static async Task<SKBitmap> LoadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return Decode(buffer.ToArray());
    }

    /// <inheritdoc cref="LoadAsync"/>
    public static SKBitmap Decode(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data)
                          ?? throw new UnreadableImageException("The data is not a supported image");

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0)
        {
            throw new UnreadableImageException("The image has no size");
        }
        if ((long)info.Width * info.Height > MaxPixels)
        {
            throw new UnreadableImageException($"Image of {info.Width}x{info.Height} exceeds the {MaxPixels} pixel limit");
        }

        // Decoding into an sRGB target converts wide-gamut photos (Display P3) using their ICC profile.
        var target = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        var origin = codec.EncodedOrigin;
        var decoded = DecodePixels(codec, target);
        // Without a rotation the decoded bitmap itself goes to the caller, who then owns it.
        if (origin == SKEncodedOrigin.TopLeft) return decoded;
        using (decoded)
        {
            return Orient(decoded, origin);
        }
    }

    private static SKBitmap DecodePixels(SKCodec codec, SKImageInfo target)
    {
        var decoded = new SKBitmap(target);
        try
        {
            var result = codec.GetPixels(target, decoded.GetPixels());
            if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            {
                throw new UnreadableImageException($"The image could not be decoded ({result})");
            }
            return decoded;
        }
        catch
        {
            decoded.Dispose();
            throw;
        }
    }

    /// <summary>Applies an EXIF orientation to the pixels; returns <paramref name="source"/> itself for TopLeft.</summary>
    internal static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft) return source;

        // Origins 5-8 swap width and height.
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var w = swap ? source.Height : source.Width;
        var h = swap ? source.Width : source.Height;

        // x' = ScaleX * x + SkewX * y + TransX, y' = SkewY * x + ScaleY * y + TransY (in output pixels)
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, w, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, w, -1, 0, h, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, h, 0, 0, 1),
            _ => SKMatrix.Identity
        };

        var oriented = new SKBitmap(new SKImageInfo(w, h, source.ColorType, source.AlphaType, source.ColorSpace));
        using var canvas = new SKCanvas(oriented);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        using var image = SKImage.FromBitmap(source);
        // The matrix only flips and turns by whole pixels, so nearest sampling copies them exactly.
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), null);
        return oriented;
    }
}
