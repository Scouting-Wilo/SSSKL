using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>
/// Split amounts, the credit limit, Idempotency-Key, the self-delete window and correction requests.
/// Own factory: the tests change global settings, and run one after another within this class.
/// </summary>
[TestClass]
public class OrderRulesIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestInitialize]
    public async Task ResetSettings()
    {
        await SeedGlobalSettingAsync(GlobalSettingsKeys.MinimumSaldo, "");
        await SeedGlobalSettingAsync(GlobalSettingsKeys.OrderSelfDeleteHours, "");
    }

    private static object Order(Guid productId, IEnumerable<string> userIds, int amount = 1, bool split = false) =>
        new { products = new[] { productId }, users = userIds.Select(Guid.Parse).ToArray(), amount, split };

    private static HttpRequestMessage OrderRequest(object body, string? key) =>
        new(HttpMethod.Post, "/api/v1/order")
        {
            Content = JsonContent.Create(body),
            Headers = { { "Idempotency-Key", key ?? Guid.NewGuid().ToString() } }
        };

    private async Task<Guid> PlaceOrderAsync(HttpClient client, Guid productId, string userId, decimal _ = 0)
    {
        var response = await client.PostAsJsonAsync("/api/v1/order", Order(productId, [userId]), CT);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var placed = await ReadJsonAsync<JsonElement>(response);
        return placed.GetProperty("orderIds")[0].GetGuid();
    }

    private Task AgeOrderAsync(Guid orderId, TimeSpan age) =>
        WithDbAsync(db => db.Order.Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CreatedOn, DateTime.UtcNow - age), CT));

    [TestMethod]
    public async Task SplitOneItemOverTwo_LowersStockByOne()
    {
        var product = await SeedProductAsync(price: 3.00m, stock: 10);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var other = await CreateUserAsync(Roles.User, saldo: 10m);

        var response = await client.PostAsJsonAsync("/api/v1/order", Order(product.Id, [user.Id, other.Id], amount: 1, split: true), CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        (await GetStockAsync(product.Id)).Should().Be(9);
        var amounts = await WithDbAsync(db => db.Order.Where(o => o.Product!.Id == product.Id).Select(o => o.Amount).ToListAsync(CT));
        amounts.Sum().Should().Be(1);
        (await GetSaldoAsync(user.Id)).Should().Be(8.50m);
        (await GetSaldoAsync(other.Id)).Should().Be(8.50m);
    }

    [TestMethod]
    public async Task MinimumSaldo_RefusesOrdersThatGoBelowIt()
    {
        await SeedGlobalSettingAsync(GlobalSettingsKeys.MinimumSaldo, "-5");
        var product = await SeedProductAsync(price: 2.00m, stock: 10);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: -4m);

        var response = await client.PostAsJsonAsync("/api/v1/order", Order(product.Id, [user.Id]), CT);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await response.Content.ReadAsStringAsync(CT);
        body.Should().Contain("Onvoldoende saldo").And.Contain("\"code\":\"minimum_saldo\"");
        (await GetSaldoAsync(user.Id)).Should().Be(-4m);
        (await GetStockAsync(product.Id)).Should().Be(10);
    }

    [TestMethod]
    public async Task IdempotencyKey_RepeatedRequest_ChargesOnceAndReturnsTheSameOrders()
    {
        var product = await SeedProductAsync(price: 2.00m, stock: 10);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(OrderRequest(Order(product.Id, [user.Id]), key), CT);
        var second = await client.SendAsync(OrderRequest(Order(product.Id, [user.Id]), key), CT);

        first.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(first));
        second.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(second));
        (await ReadJsonAsync<JsonElement>(second)).GetProperty("orderIds").GetRawText()
            .Should().Be((await ReadJsonAsync<JsonElement>(first)).GetProperty("orderIds").GetRawText());
        (await GetSaldoAsync(user.Id)).Should().Be(8m);
        (await GetStockAsync(product.Id)).Should().Be(9);
    }

    [TestMethod]
    public async Task IdempotencyKey_ReusedForADifferentOrder_Returns409()
    {
        var product = await SeedProductAsync(price: 2.00m, stock: 10);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var key = Guid.NewGuid().ToString();

        (await client.SendAsync(OrderRequest(Order(product.Id, [user.Id]), key), CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        var other = await client.SendAsync(OrderRequest(Order(product.Id, [user.Id], amount: 2), key), CT);

        other.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetSaldoAsync(user.Id)).Should().Be(8m);
    }

    [TestMethod]
    public async Task IdempotencyKey_IsPerAccount()
    {
        var product = await SeedProductAsync(price: 2.00m, stock: 10);
        var (alice, aliceUser) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var (bob, bobUser) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var key = Guid.NewGuid().ToString();

        (await alice.SendAsync(OrderRequest(Order(product.Id, [aliceUser.Id]), key), CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await bob.SendAsync(OrderRequest(Order(product.Id, [bobUser.Id]), key), CT)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await GetSaldoAsync(bobUser.Id)).Should().Be(8m);
    }

    [TestMethod]
    public async Task IdempotencyKey_TooLong_Returns400()
    {
        var product = await SeedProductAsync();
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);

        var response = await client.SendAsync(OrderRequest(Order(product.Id, [user.Id]), new string('x', 101)), CT);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [TestMethod]
    public async Task DeleteOwnOrder_AfterTheWindow_Returns403AndKeepsTheOrder()
    {
        var product = await SeedProductAsync(price: 2.00m);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var orderId = await PlaceOrderAsync(client, product.Id, user.Id);
        await AgeOrderAsync(orderId, TimeSpan.FromHours(25));

        var personal = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/order/personal", CT));
        personal.GetProperty("items")[0].GetProperty("canDelete").GetBoolean().Should().BeFalse();

        (await client.DeleteAsync($"/api/v1/order/{orderId}", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsJsonAsync("/api/v1/order/undo", new { orderIds = new[] { orderId } }, CT)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden, "undo follows the same window");
        (await GetSaldoAsync(user.Id)).Should().Be(8m);
    }

    [TestMethod]
    public async Task DeleteOwnOrder_WithinTheWindow_Refunds()
    {
        var product = await SeedProductAsync(price: 2.00m);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var orderId = await PlaceOrderAsync(client, product.Id, user.Id);
        await AgeOrderAsync(orderId, TimeSpan.FromHours(23));

        (await client.DeleteAsync($"/api/v1/order/{orderId}", CT)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetSaldoAsync(user.Id)).Should().Be(10m);
    }

    [TestMethod]
    public async Task Correction_RequestThenApprove_RefundsAndNotifies()
    {
        var product = await SeedProductAsync(price: 2.00m, stock: 10);
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var orderId = await PlaceOrderAsync(client, product.Id, user.Id);
        await AgeOrderAsync(orderId, TimeSpan.FromDays(3));

        var request = await client.PostAsJsonAsync($"/api/v1/order/{orderId}/correction", new { reason = "Niet besteld" }, CT);
        request.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(request));
        var correctionId = (await ReadJsonAsync<JsonElement>(request)).GetProperty("id").GetGuid();

        (await client.PostAsJsonAsync($"/api/v1/order/{orderId}/correction", new { reason = "Nog eens" }, CT)).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
        var personal = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/order/personal", CT));
        personal.GetProperty("items")[0].GetProperty("correctionStatus").GetString().Should().Be("Pending");

        var pending = await ReadJsonAsync<JsonElement>(await admin.GetAsync("/api/v1/order/corrections?status=Pending", CT));
        pending.GetProperty("items").EnumerateArray().Should().Contain(c => c.GetProperty("id").GetGuid() == correctionId);

        var approve = await admin.PostAsJsonAsync($"/api/v1/order/corrections/{correctionId}/approve", new { note = "Klopt" }, CT);
        approve.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(approve));

        (await GetSaldoAsync(user.Id)).Should().Be(10m);
        (await GetStockAsync(product.Id)).Should().Be(10);
        (await WithDbAsync(db => db.Order.AnyAsync(o => o.Id == orderId, CT))).Should().BeFalse();
        (await WithDbAsync(db => db.Notification.AnyAsync(n => n.UserId == user.Id && n.Title == "Correctie goedgekeurd", CT))).Should().BeTrue();
        (await admin.PostAsJsonAsync($"/api/v1/order/corrections/{correctionId}/reject", new { }, CT)).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
    }

    [TestMethod]
    public async Task Correction_ForSomeoneElsesOrder_Returns403()
    {
        var product = await SeedProductAsync();
        var (client, user) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var (stranger, _) = await CreateAuthenticatedClientAsync(Roles.User);
        var orderId = await PlaceOrderAsync(client, product.Id, user.Id);

        (await stranger.PostAsJsonAsync($"/api/v1/order/{orderId}/correction", new { reason = "Niet van mij" }, CT)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [TestMethod]
    public async Task Corrections_AdminOnly()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        (await client.GetAsync("/api/v1/order/corrections", CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsJsonAsync($"/api/v1/order/corrections/{Guid.NewGuid()}/approve", new { }, CT)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }
}
