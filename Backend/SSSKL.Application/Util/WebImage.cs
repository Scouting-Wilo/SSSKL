using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace SSSKL.Application.Util;

/// <summary>
/// Re-encodes an uploaded photo for the web (event images, which are public through the share page): applies
/// the EXIF orientation, converts it to sRGB, drops all metadata (EXIF incl. GPS, XMP, IPTC, ICC), downscales it
/// to at most <see cref="MaxLongSide"/> pixels on the long side (never upscales) and saves it as a JPEG.
/// ImageSharp can't decode HEIC/HEIF, so those are refused like any other undecodable file.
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

    private static readonly DecoderOptions Decoder = new()
    {
        MaxFrames = 1,
        // Converts wide-gamut photos (Display P3) to sRGB, so they look right once the ICC profile is gone.
        ColorProfileHandling = ColorProfileHandling.Convert
    };

    /// <summary>True for content types the server can't decode (HEIC/HEIF).</summary>
    public static bool IsHeic(string? contentType) =>
        contentType != null &&
        (contentType.Equals("image/heic", StringComparison.OrdinalIgnoreCase) ||
         contentType.Equals("image/heif", StringComparison.OrdinalIgnoreCase));

    /// <summary>The re-encoded JPEG, positioned at the start.</summary>
    /// <exception cref="ArgumentException">The data isn't an image ImageSharp can decode, or it is too large.</exception>
    public static async Task<MemoryStream> ReencodeAsync(Stream input, CancellationToken cancellationToken = default)
    {
        Image image;
        try
        {
            image = await SafeImageLoader.LoadAsync(input, Decoder, cancellationToken);
        }
        catch (Exception ex) when (ex is ImageFormatException or NotSupportedException or InvalidDataException)
        {
            throw new ArgumentException(UnreadableMessage, ex);
        }

        using (image)
        {
            image.Mutate(x =>
            {
                x.AutoOrient();
                var longSide = Math.Max(image.Width, image.Height);
                if (longSide > MaxLongSide)
                {
                    x.Resize(new ResizeOptions { Size = new Size(MaxLongSide, MaxLongSide), Mode = ResizeMode.Max });
                }
            });

            // JPEG has no alpha: transparent areas (PNG, WebP) become white instead of black.
            image.Mutate(x => x.BackgroundColor(Color.White));
            StripMetadata(image);

            var output = new MemoryStream();
            await image.SaveAsJpegAsync(output, new JpegEncoder { Quality = JpegQuality, SkipMetadata = true }, cancellationToken);
            output.Position = 0;
            return output;
        }
    }

    private static void StripMetadata(Image image)
    {
        image.Metadata.ExifProfile = null;
        image.Metadata.XmpProfile = null;
        image.Metadata.IptcProfile = null;
        image.Metadata.IccProfile = null;
        image.Metadata.CicpProfile = null;
        foreach (var frame in image.Frames)
        {
            frame.Metadata.ExifProfile = null;
            frame.Metadata.XmpProfile = null;
            frame.Metadata.IptcProfile = null;
            frame.Metadata.IccProfile = null;
            frame.Metadata.CicpProfile = null;
        }
    }
}
