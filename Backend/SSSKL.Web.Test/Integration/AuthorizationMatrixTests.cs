using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AwesomeAssertions;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>
/// Guards the [Authorize] attributes: each row is a request that must be rejected for the given caller.
/// Bodies are minimal because authorization runs before model binding.
/// </summary>
[TestClass]
public class AuthorizationMatrixTests : IntegrationTestBase
{
    private const string Anonymous = "Anonymous";

    private static SssklWebApplicationFactory _factory = null!;
    private static readonly ConcurrentDictionary<string, string> Tokens = new();
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup()
    {
        Tokens.Clear();
        await _factory.DisposeAsync();
    }

    public static IEnumerable<object[]> Rows()
    {
        var id = Guid.NewGuid();
        // Anonymous callers are challenged on authenticated endpoints.
        yield return ["GET", "/api/v1/order/personal", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/order/initialize", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/announcement", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/events", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/notifications", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/applicationuser/me", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/topup/personal", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["POST", "/api/v1/quote", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/search?q=test", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/productwish", Anonymous, HttpStatusCode.Unauthorized];
        // Product wishes: members and admins; only admins change the status.
        yield return ["GET", "/api/v1/productwish", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/productwish", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["PUT", $"/api/v1/productwish/{id}/status", Roles.User, HttpStatusCode.Forbidden];
        // Gift draws (lootjes): members and admins; review accounts only read.
        yield return ["GET", "/api/v1/giftdraw", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/giftdraw", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/giftdraw", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["POST", $"/api/v1/giftdraw/{id}/join", Roles.Reviewer, HttpStatusCode.Forbidden];
        // Admin-only endpoints reject regular users.
        yield return ["GET", "/api/v1/order", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/order/export/csv", Roles.User, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/topup", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/topup", Roles.User, HttpStatusCode.Forbidden];
        yield return ["DELETE", $"/api/v1/topup/{id}", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/product", Roles.User, HttpStatusCode.Forbidden];
        yield return ["PUT", $"/api/v1/product/{id}", Roles.User, HttpStatusCode.Forbidden];
        yield return ["DELETE", $"/api/v1/product/{id}", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/announcement", Roles.User, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/roles/admin", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/roles", Roles.User, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/applicationuser/admin", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/applicationuser/stats/recalculate-all", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/notifications/custom", Roles.User, HttpStatusCode.Forbidden];
        yield return ["PUT", "/api/v1/globalsettings/QuotesFeatureAllowedRoles", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/livedisplaymeme", Roles.User, HttpStatusCode.Forbidden];
        yield return ["DELETE", $"/api/v1/livedisplaymeme/{id}", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/livedisplaymeme", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/livedisplaymeme", Anonymous, HttpStatusCode.Unauthorized];
        // Kiosk accounts can order but not create events or manage stock.
        yield return ["POST", "/api/v1/events", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/product", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/topup", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/search?q=test", Roles.Kiosk, HttpStatusCode.Forbidden];
        // Guests (unconfirmed members) can't order, see roles or create events.
        yield return ["POST", "/api/v1/order", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/roles", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/events", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["POST", $"/api/v1/events/{id}/rsvp", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/search?q=test", Roles.Guest, HttpStatusCode.Forbidden];
        // Date polls are for members only.
        yield return ["GET", "/api/v1/eventpolls", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/eventpolls", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/eventpolls", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["PUT", $"/api/v1/eventpolls/{id}/options/{id}/answer", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/eventpolls", Roles.Kiosk, HttpStatusCode.Forbidden];
        // Admin overviews: "Te doen" and the treasurer's page.
        yield return ["GET", "/api/v1/admin/todo", Roles.User, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/admin/todo", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/admin/treasury", Roles.User, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/admin/treasury", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/today", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/today", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/today", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/invitelink", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/invitelink", Roles.User, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/invitelink", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["DELETE", $"/api/v1/invitelink/{id}", Roles.User, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/applicationuser/me/birthday", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["PUT", "/api/v1/applicationuser/me/birthday", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["PUT", "/api/v1/applicationuser/me/birthday", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/yearinreview", Anonymous, HttpStatusCode.Unauthorized];
        yield return ["GET", "/api/v1/yearinreview/me", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/yearinreview/me", Roles.Kiosk, HttpStatusCode.Forbidden];
        // Guests wait for approval: member data is closed to them (MembershipFilter).
        yield return ["GET", "/api/v1/applicationuser", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", $"/api/v1/applicationuser/{id}/profile", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/events", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/announcement", Roles.Guest, HttpStatusCode.Forbidden];
        // Review accounts are read-only.
        yield return ["POST", "/api/v1/order", Roles.Reviewer, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/saldotransfer", Roles.Reviewer, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/saldotransfer", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/saldotransfer", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/saldotransfer", Roles.Kiosk, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/saldotransfer/recipients", Roles.Guest, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/quote", Roles.Reviewer, HttpStatusCode.Forbidden];
        yield return ["POST", "/api/v1/events", Roles.Reviewer, HttpStatusCode.Forbidden];
        yield return ["GET", "/api/v1/order", Roles.Reviewer, HttpStatusCode.Forbidden];
        // The place search spends the Google quota: members and admins only.
        yield return ["GET", "/api/v1/events/places?query=Wilo", Anonymous, HttpStatusCode.Unauthorized];
    }

    public static string RowName(System.Reflection.MethodInfo _, object?[]? data) =>
        data is null ? "row" : $"{data[2]} {data[0]} {data[1]} -> {(int)(HttpStatusCode)data[3]!}";

    [TestMethod]
    [DynamicData(nameof(Rows), DynamicDataDisplayName = nameof(RowName))]
    public async Task Endpoint_RejectsCaller(string method, string url, string caller, HttpStatusCode expected)
    {
        var client = AnonymousClient();
        if (caller != Anonymous)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenFor(caller));
        }

        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (url == "/api/v1/events")
        {
            // [Consumes("multipart/form-data")] answers 415 before authorization for other content types.
            request.Content = new MultipartFormDataContent { { new StringContent("x"), "Title" } };
        }
        else if (method is "POST" or "PUT")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        var response = await client.SendAsync(request, CT);

        response.StatusCode.Should().Be(expected, await Describe(response));
    }

    private async Task<string> TokenFor(string role)
    {
        if (Tokens.TryGetValue(role, out var token)) return token;
        token = await GetAccessTokenAsync(await CreateUserAsync(role));
        return Tokens.GetOrAdd(role, token);
    }
}
