using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class SaldoHistoryIntegrationTests : IntegrationTestBase
{
    private const string Url = "/api/v1/saldohistory";

    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task Get_ListsTransfersAndOrders_NewestFirst_WithTheBalanceAfterEach()
    {
        var (client, me) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 20m);
        var other = await CreateUserAsync(Roles.User, saldo: 5m);
        var product = await SeedProductAsync(price: 1.5m);

        (await client.PostAsJsonAsync("/api/v1/saldotransfer", new { recipientId = other.Id, amount = 4m, message = "Pizza" }, CT))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var order = await client.PostAsJsonAsync("/api/v1/order",
            new { products = new[] { product.Id }, users = new[] { Guid.Parse(me.Id) }, amount = 2, split = false }, CT);
        order.IsSuccessStatusCode.Should().BeTrue(await Describe(order));

        var response = await client.GetAsync(Url, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var page = await ReadJsonAsync<JsonElement>(response);
        page.GetProperty("currentSaldo").GetDecimal().Should().Be(13m);
        page.GetProperty("totalCount").GetInt32().Should().Be(2);
        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("kind").GetString()).Should().Equal("order", "transferOut");
        items[0].GetProperty("amount").GetDecimal().Should().Be(-3m);
        items[0].GetProperty("quantity").GetInt32().Should().Be(2);
        items[0].GetProperty("balanceAfter").GetDecimal().Should().Be(13m);
        items[1].GetProperty("amount").GetDecimal().Should().Be(-4m);
        items[1].GetProperty("otherUserId").GetString().Should().Be(other.Id);
        items[1].GetProperty("description").GetString().Should().Be("Pizza");
        items[1].GetProperty("balanceAfter").GetDecimal().Should().Be(16m);

        var filtered = await ReadJsonAsync<JsonElement>(await client.GetAsync($"{Url}?filter=transfers", CT));
        filtered.GetProperty("totalCount").GetInt32().Should().Be(1);
        filtered.GetProperty("items")[0].GetProperty("balanceAfter").ValueKind.Should().Be(JsonValueKind.Null);

        // The recipient sees it as incoming
        var otherClient = await LoginAsync(other);
        var theirs = await ReadJsonAsync<JsonElement>(await otherClient.GetAsync(Url, CT));
        theirs.GetProperty("items")[0].GetProperty("kind").GetString().Should().Be("transferIn");
    }

    [TestMethod]
    public async Task Get_UnknownFilter_Returns400()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await client.GetAsync($"{Url}?filter=bier", CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, await Describe(response));
    }

    [TestMethod]
    public async Task Get_PendingGuest_IsRefused()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.Guest);

        var response = await client.GetAsync(Url, CT);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
