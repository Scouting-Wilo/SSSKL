using AwesomeAssertions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using SSSKL.Application.Util;

namespace SSSKL.Application.Test.Util;

[TestClass]
public class WebImageTests
{
    public TestContext TestContext { get; set; } = null!;

    private static MemoryStream Jpeg(int width, int height, Action<Image<Rgba32>>? configure = null)
    {
        using var image = new Image<Rgba32>(width, height, Color.CornflowerBlue.ToPixel<Rgba32>());
        configure?.Invoke(image);
        var stream = new MemoryStream();
        image.SaveAsJpeg(stream);
        stream.Position = 0;
        return stream;
    }

    [TestMethod]
    public async Task Reencode_RemovesExifIncludingGps()
    {
        using var input = Jpeg(40, 30, image =>
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            exif.SetValue(ExifTag.GPSLatitude, [new Rational(52), new Rational(5), new Rational(0)]);
            exif.SetValue(ExifTag.Make, "Phone");
            image.Metadata.ExifProfile = exif;
        });
        (await Image.IdentifyAsync(input, TestContext.CancellationToken)).Metadata.ExifProfile.Should().NotBeNull("the test image must carry EXIF");
        input.Position = 0;

        await using var output = await WebImage.ReencodeAsync(input, TestContext.CancellationToken);

        var info = await Image.IdentifyAsync(output, TestContext.CancellationToken);
        info.Metadata.ExifProfile.Should().BeNull();
        info.Metadata.XmpProfile.Should().BeNull();
        info.Metadata.IptcProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        info.Metadata.DecodedImageFormat.Should().Be(JpegFormat.Instance);
    }

    [TestMethod]
    public async Task ReencodeSquare_CropsTheCentreSquareAndScalesItDown()
    {
        using var input = Jpeg(1200, 800);

        await using var output = await WebImage.ReencodeSquareAsync(input, 512, TestContext.CancellationToken);

        var info = await Image.IdentifyAsync(output, TestContext.CancellationToken);
        info.Width.Should().Be(512);
        info.Height.Should().Be(512);
        info.Metadata.DecodedImageFormat.Should().Be(JpegFormat.Instance);
    }

    [TestMethod]
    public async Task ReencodeSquare_NeverUpscales()
    {
        using var input = Jpeg(300, 200);

        await using var output = await WebImage.ReencodeSquareAsync(input, 512, TestContext.CancellationToken);

        var info = await Image.IdentifyAsync(output, TestContext.CancellationToken);
        info.Width.Should().Be(200);
        info.Height.Should().Be(200);
    }

    [TestMethod]
    public async Task Reencode_CapsTheLongSide()
    {
        using var input = Jpeg(3000, 1500);

        await using var output = await WebImage.ReencodeAsync(input, TestContext.CancellationToken);

        var info = await Image.IdentifyAsync(output, TestContext.CancellationToken);
        info.Width.Should().Be(WebImage.MaxLongSide);
        info.Height.Should().Be(1024);
    }

    [TestMethod]
    public async Task Reencode_NeverUpscales()
    {
        using var input = Jpeg(300, 200);

        await using var output = await WebImage.ReencodeAsync(input, TestContext.CancellationToken);

        var info = await Image.IdentifyAsync(output, TestContext.CancellationToken);
        info.Width.Should().Be(300);
        info.Height.Should().Be(200);
    }

    [TestMethod]
    public async Task Reencode_AppliesTheExifOrientation()
    {
        // Orientation 6: the camera stored a landscape buffer of a portrait photo, rotate 90 degrees to show it.
        using var input = Jpeg(40, 20, image =>
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Orientation, (ushort)6);
            image.Metadata.ExifProfile = exif;
        });

        await using var output = await WebImage.ReencodeAsync(input, TestContext.CancellationToken);

        var info = await Image.IdentifyAsync(output, TestContext.CancellationToken);
        info.Width.Should().Be(20);
        info.Height.Should().Be(40);
        info.Metadata.ExifProfile.Should().BeNull("the orientation is baked into the pixels");
    }

    [TestMethod]
    public async Task Reencode_TurnsPngIntoJpeg()
    {
        using var png = new MemoryStream();
        using (var image = new Image<Rgba32>(10, 10))
        {
            await image.SaveAsPngAsync(png, TestContext.CancellationToken);
        }
        png.Position = 0;

        await using var output = await WebImage.ReencodeAsync(png, TestContext.CancellationToken);

        (await Image.DetectFormatAsync(output, TestContext.CancellationToken)).Should().Be(JpegFormat.Instance);
    }

    [TestMethod]
    public async Task Reencode_UndecodableData_ThrowsArgumentExceptionWithDutchMessage()
    {
        using var input = new MemoryStream([0, 1, 2, 3, 4]);

        var act = () => WebImage.ReencodeAsync(input, TestContext.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(WebImage.UnreadableMessage);
    }

    [TestMethod]
    [DataRow("image/heic", true)]
    [DataRow("IMAGE/HEIF", true)]
    [DataRow("image/jpeg", false)]
    [DataRow(null, false)]
    public void IsHeic_RecognisesHeicAndHeif(string? contentType, bool expected) =>
        WebImage.IsHeic(contentType).Should().Be(expected);
}
