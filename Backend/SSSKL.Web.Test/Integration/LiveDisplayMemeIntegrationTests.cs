using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Services;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>The live display memes: anyone reads them, admins add and remove them.</summary>
[TestClass]
public class LiveDisplayMemeIntegrationTests : IntegrationTestBase
{
    // Smallest valid PNG (1x1 transparent pixel).
    private const string PngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task Memes_AddListServeDelete()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        var added = await admin.PostAsJsonAsync("/api/v1/livedisplaymeme",
            new { fileName = "grap.png", contentType = "image/png", base64Content = PngBase64 }, CT);
        added.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(added));
        var meme = await ReadJsonAsync<JsonElement>(added);
        var id = meme.GetProperty("id").GetGuid();
        var imageUrl = meme.GetProperty("imageUrl").GetString();
        imageUrl.Should().Be($"/api/v1/blob/meme/image/{id}");

        // The live display runs without signing in.
        var list = await ReadJsonAsync<JsonElement>(await AnonymousClient().GetAsync("/api/v1/livedisplaymeme", CT));
        list.EnumerateArray().Select(m => m.GetProperty("id").GetGuid()).Should().Contain(id);
        var image = await AnonymousClient().GetAsync(imageUrl, CT);
        image.StatusCode.Should().Be(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");

        (await admin.DeleteAsync($"/api/v1/livedisplaymeme/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.DeleteAsync($"/api/v1/livedisplaymeme/{id}", CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await AnonymousClient().GetAsync(imageUrl, CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var after = await ReadJsonAsync<JsonElement>(await AnonymousClient().GetAsync("/api/v1/livedisplaymeme", CT));
        after.EnumerateArray().Select(m => m.GetProperty("id").GetGuid()).Should().NotContain(id);
    }

    [TestMethod]
    public async Task Add_NotAnImage_Returns400()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        var garbage = await admin.PostAsJsonAsync("/api/v1/livedisplaymeme",
            new { fileName = "x.png", contentType = "image/png", base64Content = Convert.ToBase64String("not an image"u8.ToArray()) }, CT);
        garbage.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var heic = await admin.PostAsJsonAsync("/api/v1/livedisplaymeme",
            new { fileName = "x.heic", contentType = "image/heic", base64Content = PngBase64 }, CT);
        heic.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public void BuiltInMemes_AreEmbedded_AndOpen()
    {
        var memes = DefaultMemesImportService.BuiltInMemes();

        memes.Should().HaveCount(20);
        memes.Should().OnlyContain(m => m.FileName.EndsWith(".jpg"));
        using var first = memes[0].Open();
        first.Length.Should().BeGreaterThan(0);
    }
}
