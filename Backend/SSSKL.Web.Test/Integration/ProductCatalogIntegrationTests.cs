using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>Product categories and pictures (the POS grouping).</summary>
[TestClass]
public class ProductCatalogIntegrationTests : IntegrationTestBase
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

    private static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..20];

    [TestMethod]
    public async Task Categories_CreateAssignReorderDelete_AreReflectedInProductsAndOrderInitialize()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var beerName = UniqueName("Bier");
        var softName = UniqueName("Fris");
        var beer = await ReadJsonAsync<JsonElement>(await admin.PostAsJsonAsync("/api/v1/productcategory", new { name = beerName }, CT));
        var softResponse = await admin.PostAsJsonAsync("/api/v1/productcategory", new { name = softName }, CT);
        softResponse.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(softResponse));
        var soft = await ReadJsonAsync<JsonElement>(softResponse);
        var beerId = beer.GetProperty("id").GetGuid();
        var softId = soft.GetProperty("id").GetGuid();

        (await admin.PostAsJsonAsync("/api/v1/productcategory", new { name = beerName }, CT))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        var create = await admin.PostAsJsonAsync("/api/v1/product", new
        {
            name = UniqueName("Pils"), price = 1.5m, stock = 10, enableLeaderboard = true, categoryId = beerId
        }, CT);
        create.StatusCode.Should().Be(HttpStatusCode.Created, await Describe(create));
        var product = await ReadJsonAsync<JsonElement>(create);
        product.GetProperty("categoryId").GetGuid().Should().Be(beerId);
        product.GetProperty("categoryName").GetString().Should().Be(beerName);
        var productId = product.GetProperty("id").GetGuid();

        // Reorder: the second category first
        var all = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/productcategory", CT));
        var ids = all.EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).Where(id => id != softId).ToList();
        ids.Insert(0, softId);
        var reorder = await admin.PutAsJsonAsync("/api/v1/productcategory/order", new { ids }, CT);
        reorder.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(reorder));
        (await ReadJsonAsync<JsonElement>(reorder)).EnumerateArray().First().GetProperty("id").GetGuid().Should().Be(softId);

        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var init = await ReadJsonAsync<JsonElement>(await member.GetAsync("/api/v1/order/initialize", CT));
        init.GetProperty("categories").EnumerateArray().First().GetProperty("id").GetGuid().Should().Be(softId);
        init.GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == productId)
            .GetProperty("categoryName").GetString().Should().Be(beerName);

        // An update without categoryId (older clients) keeps it
        var update = await admin.PutAsJsonAsync($"/api/v1/product/{productId}", new
        {
            id = productId, name = product.GetProperty("name").GetString(), price = 2m, stock = 10, enableLeaderboard = true
        }, CT);
        update.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(update));
        (await ReadJsonAsync<JsonElement>(await admin.GetAsync($"/api/v1/product/{productId}", CT)))
            .GetProperty("categoryId").GetGuid().Should().Be(beerId);

        // Deleting the category moves the product to "no category"
        (await admin.DeleteAsync($"/api/v1/productcategory/{beerId}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var after = await ReadJsonAsync<JsonElement>(await admin.GetAsync($"/api/v1/product/{productId}", CT));
        after.GetProperty("categoryId").ValueKind.Should().Be(JsonValueKind.Null);
        after.GetProperty("categoryName").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [TestMethod]
    public async Task Categories_AsUser_CanReadButNotChange()
    {
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await member.GetAsync("/api/v1/productcategory", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await member.PostAsJsonAsync("/api/v1/productcategory", new { name = UniqueName("X") }, CT))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Image_UploadServeReplaceDelete()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var product = await SeedProductAsync(name: UniqueName("Chips"));
        var body = new { fileName = "chips.png", contentType = "image/png", base64Content = PngBase64 };

        var upload = await admin.PostAsJsonAsync($"/api/v1/product/{product.Id}/image", body, CT);

        upload.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(upload));
        var imageUrl = (await ReadJsonAsync<JsonElement>(upload)).GetProperty("imageUrl").GetString();
        imageUrl.Should().StartWith("/api/v1/blob/product/image/");
        var image = await AnonymousClient().GetAsync(imageUrl, CT);
        image.StatusCode.Should().Be(HttpStatusCode.OK);
        image.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");

        var replaced = await admin.PostAsJsonAsync($"/api/v1/product/{product.Id}/image", body, CT);
        var newUrl = (await ReadJsonAsync<JsonElement>(replaced)).GetProperty("imageUrl").GetString();
        newUrl.Should().NotBe(imageUrl);
        (await AnonymousClient().GetAsync(imageUrl, CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await admin.DeleteAsync($"/api/v1/product/{product.Id}/image", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ReadJsonAsync<JsonElement>(await admin.GetAsync($"/api/v1/product/{product.Id}", CT)))
            .GetProperty("imageUrl").ValueKind.Should().Be(JsonValueKind.Null);
        (await AnonymousClient().GetAsync(newUrl, CT)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Image_NotAnImage_Returns400_AsUser_Returns403()
    {
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var (member, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var product = await SeedProductAsync(name: UniqueName("Cola"));

        var garbage = await admin.PostAsJsonAsync($"/api/v1/product/{product.Id}/image",
            new { fileName = "x.png", contentType = "image/png", base64Content = Convert.ToBase64String("not an image"u8.ToArray()) }, CT);
        garbage.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await member.PostAsJsonAsync($"/api/v1/product/{product.Id}/image",
            new { fileName = "x.png", contentType = "image/png", base64Content = PngBase64 }, CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
