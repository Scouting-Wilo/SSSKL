using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

namespace SSSKL.Application.Test.Util;

/// <summary>Builds test images with SkiaSharp and inspects the JPEG segments of encoded output.</summary>
internal static class TestImages
{
    public static byte[] Jpeg(int width, int height, SKColor? color = null)
    {
        using var bitmap = Filled(width, height, color ?? SKColors.CornflowerBlue);
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    public static byte[] Png(int width, int height, SKColor? color = null)
    {
        using var bitmap = Filled(width, height, color ?? SKColors.Transparent);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public static MemoryStream JpegStream(int width, int height) => new(Jpeg(width, height));

    public static MemoryStream PngStream(int width, int height) => new(Png(width, height));

    private static SKBitmap Filled(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        bitmap.Erase(color);
        return bitmap;
    }

    /// <summary>
    /// Inserts an APP1 EXIF segment right after the JPEG's SOI marker, with a camera make, an optional orientation
    /// and, when <paramref name="gps"/> is set, a GPS IFD (latitude ref "N").
    /// </summary>
    public static byte[] WithExif(byte[] jpeg, ushort? orientation = null, bool gps = false)
    {
        var tiff = BuildTiff(orientation, gps);
        var payload = Encoding.ASCII.GetBytes("Exif\0\0").Concat(tiff).ToArray();
        return InsertSegment(jpeg, 0xE1, payload);
    }

    /// <summary>Inserts an APP1 XMP segment after the SOI marker.</summary>
    public static byte[] WithXmp(byte[] jpeg) =>
        InsertSegment(jpeg, 0xE1, Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/\0<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"/>"));

    private static byte[] InsertSegment(byte[] jpeg, byte marker, byte[] payload)
    {
        var length = payload.Length + 2;
        var segment = new byte[4 + payload.Length];
        segment[0] = 0xFF;
        segment[1] = marker;
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)length);
        payload.CopyTo(segment, 4);
        return jpeg.Take(2).Concat(segment).Concat(jpeg.Skip(2)).ToArray();
    }

    private static byte[] BuildTiff(ushort? orientation, bool gps)
    {
        // Little-endian TIFF: header, IFD0, then the GPS IFD and the data that doesn't fit in an entry.
        var entries = new List<(ushort Tag, ushort Type, uint Count, byte[] Value)>
        {
            (0x010F, 2, 6, Encoding.ASCII.GetBytes("Phone\0"))
        };
        if (orientation is { } o) entries.Add((0x0112, 3, 1, BitConverter.GetBytes(o)));
        if (gps) entries.Add((0x8825, 4, 1, new byte[4])); // offset patched below

        const int ifd0Offset = 8;
        var ifd0Size = 2 + entries.Count * 12 + 4;
        var dataOffset = ifd0Offset + ifd0Size;
        using var data = new MemoryStream();
        using var ifd = new MemoryStream();

        static void Write16(Stream s, ushort v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, v); s.Write(b); }
        static void Write32(Stream s, uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); s.Write(b); }

        var gpsIfdOffset = (uint)(dataOffset + 6); // after "Phone\0"
        Write16(ifd, (ushort)entries.Count);
        foreach (var (tag, type, count, value) in entries)
        {
            Write16(ifd, tag);
            Write16(ifd, type);
            Write32(ifd, count);
            if (tag == 0x8825)
            {
                Write32(ifd, gpsIfdOffset);
            }
            else if (value.Length <= 4)
            {
                ifd.Write(value);
                ifd.Write(new byte[4 - value.Length]);
            }
            else
            {
                Write32(ifd, (uint)(dataOffset + data.Length));
                data.Write(value);
            }
        }
        Write32(ifd, 0);

        if (gps)
        {
            Write16(data, 1);
            Write16(data, 0x0001); // GPSLatitudeRef
            Write16(data, 2);
            Write32(data, 2);
            data.Write("N\0\0\0"u8);
            Write32(data, 0);
        }

        using var tiff = new MemoryStream();
        tiff.Write("II"u8);
        Write16(tiff, 42);
        Write32(tiff, ifd0Offset);
        ifd.Position = 0;
        ifd.CopyTo(tiff);
        data.Position = 0;
        data.CopyTo(tiff);
        return tiff.ToArray();
    }

    /// <summary>The marker segments (APPn and the like) before the image data of a JPEG.</summary>
    public static List<(byte Marker, byte[] Payload)> Segments(byte[] jpeg)
    {
        var segments = new List<(byte, byte[])>();
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8) throw new InvalidDataException("Not a JPEG");
        var i = 2;
        while (i + 4 <= jpeg.Length && jpeg[i] == 0xFF)
        {
            var marker = jpeg[i + 1];
            if (marker == 0xDA) break; // start of scan: image data follows
            var length = BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(i + 2));
            segments.Add((marker, jpeg.AsSpan(i + 4, length - 2).ToArray()));
            i += 2 + length;
        }
        return segments;
    }

    /// <summary>True when the JPEG has an EXIF, XMP, IPTC or ICC segment.</summary>
    public static bool HasMetadata(byte[] jpeg) =>
        Segments(jpeg).Any(s => IsMetadata(s.Marker, s.Payload));

    private static bool IsMetadata(byte marker, byte[] payload) => marker switch
    {
        0xE1 => StartsWith(payload, "Exif\0") || StartsWith(payload, "http://ns.adobe.com/xap"), // EXIF, XMP
        0xE2 => StartsWith(payload, "ICC_PROFILE"),
        0xED => StartsWith(payload, "Photoshop"), // IPTC
        _ => false
    };

    /// <summary>The chunk types of a PNG, in order.</summary>
    public static List<string> PngChunks(byte[] png)
    {
        var chunks = new List<string>();
        var i = 8;
        while (i + 8 <= png.Length)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(i));
            chunks.Add(Encoding.ASCII.GetString(png, i + 4, 4));
            i += 12 + length;
        }
        return chunks;
    }

    private static bool StartsWith(byte[] payload, string prefix) =>
        payload.Length >= prefix.Length && Encoding.ASCII.GetString(payload, 0, prefix.Length) == prefix;

    /// <summary>The decoded format and size of encoded image data.</summary>
    public static (SKEncodedImageFormat Format, int Width, int Height, SKEncodedOrigin Origin) Inspect(byte[] bytes)
    {
        using var codec = SKCodec.Create(new MemoryStream(bytes)) ?? throw new InvalidDataException("Not an image");
        return (codec.EncodedFormat, codec.Info.Width, codec.Info.Height, codec.EncodedOrigin);
    }

    public static byte[] ReadAll(Stream stream)
    {
        if (stream.CanSeek) stream.Position = 0;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        if (stream.CanSeek) stream.Position = 0;
        return copy.ToArray();
    }
}
