using AwesomeAssertions;
using SSSKL.Application.Util;

namespace SSSKL.Application.Test.Util;

[TestClass]
public class SafeImageLoaderTests
{
    public TestContext TestContext { get; set; } = null!;

    private static byte[] Png(int width, int height) => TestImages.Png(width, height);

    // Rewrites the IHDR dimensions of a PNG without touching the pixel data: a cheap "decompression bomb"
    private static byte[] WithDeclaredSize(byte[] png, int width, int height)
    {
        var bytes = (byte[])png.Clone();
        const int ihdrData = 16; // 8 byte signature + 4 length + 4 type
        WriteBigEndian(bytes, ihdrData, width);
        WriteBigEndian(bytes, ihdrData + 4, height);
        var crc = Crc32(bytes.AsSpan(12, 4 + 13));
        WriteBigEndian(bytes, ihdrData + 13, unchecked((int)crc));
        return bytes;
    }

    private static void WriteBigEndian(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }

    [TestMethod]
    public async Task LoadAsync_NormalImage_Loads()
    {
        using var stream = new MemoryStream(Png(20, 10));
        using var image = await SafeImageLoader.LoadAsync(stream, TestContext.CancellationToken);

        image.Width.Should().Be(20);
        image.Height.Should().Be(10);
    }

    [TestMethod]
    public async Task LoadAsync_DeclaredSizeOverLimit_Throws()
    {
        var bomb = WithDeclaredSize(Png(1, 1), 50_000, 50_000);

        using var stream = new MemoryStream(bomb);
        var act = async () => await SafeImageLoader.LoadAsync(stream, TestContext.CancellationToken);

        await act.Should().ThrowAsync<UnreadableImageException>().WithMessage("*pixel limit*");
    }

    [TestMethod]
    public async Task LoadAsync_NonSeekableStream_Loads()
    {
        using var stream = new NonSeekableStream(Png(4, 4));

        using var image = await SafeImageLoader.LoadAsync(stream, TestContext.CancellationToken);

        image.Width.Should().Be(4);
    }

    [TestMethod]
    public async Task LoadAsync_NotAnImage_ThrowsUnreadableImageException()
    {
        using var stream = new MemoryStream("hello"u8.ToArray());
        var act = async () => await SafeImageLoader.LoadAsync(stream, TestContext.CancellationToken);

        await act.Should().ThrowAsync<UnreadableImageException>();
    }

    private sealed class NonSeekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }

    [TestMethod]
    public void Decode_LargeJpegWithASizeHint_DecodesAtTheSmallestScaleThatIsBigEnough()
    {
        var jpeg = TestImages.Jpeg(4000, 3000);

        using var image = SafeImageLoader.Decode(jpeg, seen => Math.Max(seen.Width, seen.Height) >= 2048);

        // JPEG scales in eighths: 5/8 is 2500 px wide, 4/8 (2000 px) would be too small.
        image.Width.Should().Be(2500);
        image.Height.Should().Be(1875);
    }

    [TestMethod]
    public void Decode_RotatedJpeg_ChecksTheHintAgainstTheSizeAsSeen()
    {
        // Stored 4000x1000, shown turned (EXIF 6) as 1000x4000: "at least 2000 px high" is about the stored width.
        var jpeg = TestImages.WithExif(TestImages.Jpeg(4000, 1000), orientation: 6);

        using var image = SafeImageLoader.Decode(jpeg, seen => seen.Height >= 2000);

        image.Width.Should().Be(500);
        image.Height.Should().Be(2000);
    }

    [TestMethod]
    public void Decode_HintNoSmallerScaleSatisfies_DecodesFullSize()
    {
        var jpeg = TestImages.Jpeg(1000, 800);

        using var image = SafeImageLoader.Decode(jpeg, seen => seen.Width >= 1000);

        image.Width.Should().Be(1000);
    }

    [TestMethod]
    public void Decode_PngWithAHint_DecodesFullSize()
    {
        using var image = SafeImageLoader.Decode(Png(1200, 900), seen => seen.Width >= 100);

        image.Width.Should().Be(1200);
    }

    [TestMethod]
    public async Task LoadAsync_ManyAtOnce_AllLoad()
    {
        var jpeg = TestImages.Jpeg(800, 600);

        var images = await Task.WhenAll(Enumerable.Range(0, SafeImageLoader.MaxConcurrentDecodes * 3)
            .Select(async _ =>
            {
                using var stream = new MemoryStream(jpeg);
                return await SafeImageLoader.LoadAsync(stream, TestContext.CancellationToken);
            }));

        images.Should().AllSatisfy(i => i.Width.Should().Be(800));
        foreach (var image in images) image.Dispose();
    }
}
