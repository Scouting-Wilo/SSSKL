using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class SearchIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static string[] Names(JsonElement result, string group, string property) =>
        result.GetProperty(group).EnumerateArray().Select(e => e.GetProperty(property).GetString()!).ToArray();

    [TestMethod]
    public async Task Search_ReturnsGroupedResults_RespectingVisibility_WithoutSaldo()
    {
        // A unique word so parallel tests' data doesn't match.
        var word = $"zq{Guid.NewGuid():N}"[..10];
        var secretRole = await CreateRoleAsync();
        var (client, me) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 12.34m);
        var member = await CreateUserAsync(Roles.User, saldo: 99m, userName: $"{word}-lid");
        await CreateUserAsync(Roles.Kiosk, userName: $"{word}-kassa");

        await WithDbAsync(async db =>
        {
            var roleEntity = await db.Roles.SingleAsync(r => r.Name == secretRole, CT);
            var start = DateTime.UtcNow.AddDays(3);
            db.Event.Add(new Event { Title = $"Open {word}", Description = "", CreatorId = me.Id, StartDateTime = start, EndDateTime = start.AddHours(2) });
            var hidden = new Event { Title = $"Geheim {word}", Description = "", CreatorId = me.Id, StartDateTime = start, EndDateTime = start.AddHours(2) };
            hidden.RequiredRoles.Add(roleEntity);
            db.Event.Add(hidden);
            db.Quote.Add(new Quote { Text = $"Iemand zei {word.ToUpperInvariant()}", CreatedById = me.Id });
            var hiddenQuote = new Quote { Text = $"Geheim {word}", CreatedById = me.Id };
            hiddenQuote.VisibleToRoles.Add(roleEntity);
            db.Quote.Add(hiddenQuote);
            await db.SaveChangesAsync(CT);
            return true;
        });
        await SeedProductAsync(price: 2.5m, name: $"Drank {word}");
        await SeedProductAsync(price: 2.5m, stock: 0, name: $"Op {word}");

        var response = await client.GetAsync($"/api/v1/search?q={word.ToUpperInvariant()}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var json = await response.Content.ReadAsStringAsync(CT);
        json.Should().NotContainEquivalentOf("saldo");
        var result = JsonDocument.Parse(json).RootElement;
        Names(result, "members", "id").Should().Equal(member.Id);
        Names(result, "events", "title").Should().Equal($"Open {word}");
        Names(result, "quotes", "snippet").Should().Equal($"Iemand zei {word.ToUpperInvariant()}");
        Names(result, "products", "name").Should().Equal($"Drank {word}");

        // With the role the restricted event and quote show up; an admin also sees sold-out products.
        await AddToRoleAsync(me, secretRole);
        var withRole = await ReadJsonAsync<JsonElement>(await client.GetAsync($"/api/v1/search?q={word}", CT));
        Names(withRole, "events", "title").Should().HaveCount(2);
        Names(withRole, "quotes", "snippet").Should().HaveCount(2);

        var (admin, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        var asAdmin = await ReadJsonAsync<JsonElement>(await admin.GetAsync($"/api/v1/search?q={word}&take=1", CT));
        Names(asAdmin, "products", "name").Should().HaveCount(1);
        Names(asAdmin, "events", "title").Should().HaveCount(1);
        var allProducts = await ReadJsonAsync<JsonElement>(await admin.GetAsync($"/api/v1/search?q={word}", CT));
        Names(allProducts, "products", "name").Should().BeEquivalentTo($"Drank {word}", $"Op {word}");
    }

    [TestMethod]
    public async Task Search_ShortQuery_ReturnsEmptyGroups()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var result = await ReadJsonAsync<JsonElement>(await client.GetAsync("/api/v1/search?q=T", CT));

        result.GetProperty("members").GetArrayLength().Should().Be(0);
        result.GetProperty("events").GetArrayLength().Should().Be(0);
    }
}
