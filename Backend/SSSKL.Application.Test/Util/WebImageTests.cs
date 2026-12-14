using AwesomeAssertions;
using SkiaSharp;
using SSSKL.Application.Util;

namespace SSSKL.Application.Test.Util;

[TestClass]
public class WebImageTests
{
    public TestContext TestContext { get; set; } = null!;

    private async Task<byte[]> Reencode(byte[] input)
    {
        using var stream = new MemoryStream(input);
        await using var output = await WebImage.ReencodeAsync(stream, TestContext.CancellationToken);
        return TestImages.ReadAll(output);
    }

    [TestMethod]
    public async Task Reencode_RemovesExifIncludingGpsAndXmp()
    {
        var input = TestImages.WithXmp(TestImages.WithExif(TestImages.Jpeg(40, 30), gps: true));
        TestImages.HasMetadata(input).Should().BeTrue("the test image must carry EXIF and XMP");

        var output = await Reencode(input);

        TestImages.HasMetadata(output).Should().BeFalse();
        TestImages.Inspect(output).Format.Should().Be(SKEncodedImageFormat.Jpeg);
    }

    [TestMethod]
    public async Task ReencodeSquare_CropsTheCentreSquareAndScalesItDown()
    {
        using var input = TestImages.JpegStream(1200, 800);

        await using var output = await WebImage.ReencodeSquareAsync(input, 512, TestContext.CancellationToken);

        var info = TestImages.Inspect(TestImages.ReadAll(output));
        info.Width.Should().Be(512);
        info.Height.Should().Be(512);
        info.Format.Should().Be(SKEncodedImageFormat.Jpeg);
    }

    [TestMethod]
    public async Task ReencodeSquare_NeverUpscales()
    {
        using var input = TestImages.JpegStream(300, 200);

        await using var output = await WebImage.ReencodeSquareAsync(input, 512, TestContext.CancellationToken);

        var info = TestImages.Inspect(TestImages.ReadAll(output));
        info.Width.Should().Be(200);
        info.Height.Should().Be(200);
    }

    [TestMethod]
    public async Task Reencode_CapsTheLongSide()
    {
        var info = TestImages.Inspect(await Reencode(TestImages.Jpeg(3000, 1500)));

        info.Width.Should().Be(WebImage.MaxLongSide);
        info.Height.Should().Be(1024);
    }

    [TestMethod]
    public async Task Reencode_NeverUpscales()
    {
        var info = TestImages.Inspect(await Reencode(TestImages.Jpeg(300, 200)));

        info.Width.Should().Be(300);
        info.Height.Should().Be(200);
    }

    [TestMethod]
    [DataRow((ushort)6)]
    [DataRow((ushort)8)]
    [DataRow((ushort)5)]
    [DataRow((ushort)7)]
    public async Task Reencode_AppliesTheExifOrientation(ushort orientation)
    {
        // Orientations 5-8: the camera stored a landscape buffer of a portrait photo, turn it to show it.
        var input = TestImages.WithExif(TestImages.Jpeg(40, 20), orientation);
        TestImages.Inspect(input).Origin.Should().Be((SKEncodedOrigin)orientation, "the test image must carry the orientation");

        var output = await Reencode(input);

        var info = TestImages.Inspect(output);
        info.Width.Should().Be(20);
        info.Height.Should().Be(40);
        info.Origin.Should().Be(SKEncodedOrigin.TopLeft, "the orientation is baked into the pixels");
    }

    [TestMethod]
    public async Task Reencode_RotatesThePixelsTheRightWay()
    {
        // A red left half and a blue right half; orientation 6 turns it 90 degrees clockwise to show it, so red ends on top.
        using var bitmap = new SKBitmap(40, 20);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Blue);
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(0, 0, 20, 20, paint);
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 95);
        var input = TestImages.WithExif(data.ToArray(), 6);

        var output = await Reencode(input);

        using var decoded = SKBitmap.Decode(output);
        var top = decoded.GetPixel(10, 5);
        var bottom = decoded.GetPixel(10, 35);
        top.Red.Should().BeGreaterThan(200);
        top.Blue.Should().BeLessThan(60);
        bottom.Blue.Should().BeGreaterThan(200);
        bottom.Red.Should().BeLessThan(60);
    }

    [TestMethod]
    public async Task Reencode_TurnsPngIntoJpegWithAWhiteBackground()
    {
        var output = await Reencode(TestImages.Png(10, 10));

        TestImages.Inspect(output).Format.Should().Be(SKEncodedImageFormat.Jpeg);
        using var decoded = SKBitmap.Decode(output);
        var pixel = decoded.GetPixel(5, 5);
        pixel.Red.Should().BeGreaterThan(245, "transparent areas become white, not black");
        pixel.Green.Should().BeGreaterThan(245);
        pixel.Blue.Should().BeGreaterThan(245);
    }

    [TestMethod]
    public async Task Reencode_UndecodableData_ThrowsArgumentExceptionWithDutchMessage()
    {
        using var input = new MemoryStream([0, 1, 2, 3, 4]);

        var act = async () => await WebImage.ReencodeAsync(input, TestContext.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(WebImage.UnreadableMessage);
    }

    [TestMethod]
    public void CoverCrop_ScalesUpToTheExactSize()
    {
        using var small = new SKBitmap(100, 100);

        using var result = WebImage.CoverCrop(small, 1200, 630);

        result.Width.Should().Be(1200);
        result.Height.Should().Be(630);
    }

    [TestMethod]
    public void EncodePng_WritesNoColourProfile()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(4, 4, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()));

        using var png = WebImage.EncodePng(bitmap);

        var text = System.Text.Encoding.ASCII.GetString(png.ToArray());
        text.Should().NotContain("iCCP").And.NotContain("eXIf").And.NotContain("iTXt");
    }

    [TestMethod]
    [DataRow("image/heic", true)]
    [DataRow("IMAGE/HEIF", true)]
    [DataRow("image/jpeg", false)]
    [DataRow(null, false)]
    public void IsHeic_RecognisesHeicAndHeif(string? contentType, bool expected) =>
        WebImage.IsHeic(contentType).Should().Be(expected);
}
