using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SkiaSharp;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class EventPhotoIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static string JpegBase64(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 80);
        return Convert.ToBase64String(data.ToArray());
    }

    private async Task<Guid> CreateEventAsync(HttpClient client)
    {
        var start = DateTime.UtcNow.Date.AddDays(-1).AddHours(19);
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Bonte avond"), "Title" },
            { new StringContent("<p>Gezellig</p>"), "Description" },
            { new StringContent(start.ToString("yyyy-MM-ddTHH:mm:ssZ")), "StartDateTime" },
            { new StringContent(start.AddHours(3).ToString("yyyy-MM-ddTHH:mm:ssZ")), "EndDateTime" },
        };
        var response = await client.PostAsync("/api/v1/events", form, CT);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(response));
        return (await ReadJsonAsync<JsonElement>(response)).GetProperty("id").GetGuid();
    }

    [TestMethod]
    public async Task Member_AddsAPhoto_OthersSeeIt_AndOnlyTheRightPeopleRemoveIt()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var (other, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var added = await member.PostAsJsonAsync($"/api/v1/events/{id}/photos",
            new { fileName = "kamp.jpg", contentType = "image/jpeg", base64Content = JpegBase64(1200, 800) }, CT);
        added.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(added));
        var photo = await ReadJsonAsync<JsonElement>(added);
        var photoId = photo.GetProperty("id").GetGuid();

        var list = await ReadJsonAsync<JsonElement>(await other.GetAsync($"/api/v1/events/{id}/photos", CT));
        list.GetProperty("items").GetArrayLength().Should().Be(1);
        list.GetProperty("items")[0].GetProperty("canDelete").GetBoolean().Should().BeFalse();
        list.GetProperty("canUpload").GetBoolean().Should().BeTrue();

        var thumbnail = await AnonymousClient().GetAsync(photo.GetProperty("thumbnailUrl").GetString(), CT);
        thumbnail.StatusCode.Should().Be(HttpStatusCode.OK);
        thumbnail.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");

        (await other.DeleteAsync($"/api/v1/events/{id}/photos/{photoId}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await organiser.DeleteAsync($"/api/v1/events/{id}/photos/{photoId}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var after = await ReadJsonAsync<JsonElement>(await member.GetAsync($"/api/v1/events/{id}/photos", CT));
        after.GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [TestMethod]
    public async Task Kiosk_CannotAddPhotos()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var (kiosk, _) = await CreateAuthenticatedClientAsync(Roles.Kiosk);

        var added = await kiosk.PostAsJsonAsync($"/api/v1/events/{id}/photos",
            new { fileName = "kamp.jpg", contentType = "image/jpeg", base64Content = JpegBase64(100, 100) }, CT);

        added.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task DeletingTheEvent_RemovesThePhotoFiles()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var added = await organiser.PostAsJsonAsync($"/api/v1/events/{id}/photos",
            new { fileName = "kamp.jpg", contentType = "image/jpeg", base64Content = JpegBase64(300, 300) }, CT);
        added.EnsureSuccessStatusCode();
        var imageUrl = (await ReadJsonAsync<JsonElement>(added)).GetProperty("imageUrl").GetString();

        (await organiser.DeleteAsync($"/api/v1/events/{id}", CT)).IsSuccessStatusCode.Should().BeTrue();

        (await AnonymousClient().GetAsync(imageUrl, CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Member_DownloadsEveryPhotoAsOneZip()
    {
        var (organiser, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var id = await CreateEventAsync(organiser);
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await member.GetAsync($"/api/v1/events/{id}/photos/archive", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        for (var i = 0; i < 2; i++)
        {
            (await organiser.PostAsJsonAsync($"/api/v1/events/{id}/photos",
                new { fileName = "kamp.jpg", contentType = "image/jpeg", base64Content = JpegBase64(400, 300) }, CT)).EnsureSuccessStatusCode();
        }

        var response = await member.GetAsync($"/api/v1/events/{id}/photos/archive", CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/zip");
        response.Content.Headers.ContentDisposition!.FileNameStar.Should().Be("Bonte avond - foto's.zip");
        await using var body = await response.Content.ReadAsStreamAsync(CT);
        using var zip = new ZipArchive(body, ZipArchiveMode.Read);
        zip.Entries.Should().HaveCount(2);
        zip.Entries.Should().OnlyContain(e => e.FullName.EndsWith(".jpg") && e.Length > 0);
    }
}
