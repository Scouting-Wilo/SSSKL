using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

[TestClass]
public class SaldoTransferIntegrationTests : IntegrationTestBase
{
    private const string Url = "/api/v1/saldotransfer";

    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task Send_MovesSaldo_AuditsAndNotifiesRecipient_AndBothSeeIt()
    {
        var (client, sender) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 20m);
        var recipient = await CreateUserAsync(Roles.User, saldo: 1m);

        var response = await client.PostAsJsonAsync(Url, new { recipientId = recipient.Id, amount = 7.5m, message = "Pizza" }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var dto = await ReadJsonAsync<JsonElement>(response);
        dto.GetProperty("amount").GetDecimal().Should().Be(7.5m);
        dto.GetProperty("incoming").GetBoolean().Should().BeFalse();
        (await GetSaldoAsync(sender.Id)).Should().Be(12.5m);
        (await GetSaldoAsync(recipient.Id)).Should().Be(8.5m);

        var audit = await WithDbAsync(db => db.AuditEntry.SingleAsync(a => a.Action == AuditActions.TopUpTransferred && a.TargetUserId == recipient.Id, CT));
        audit.Amount.Should().Be(7.5m);
        audit.ActorId.Should().Be(sender.Id);

        var notification = await WithDbAsync(db => db.Notification.SingleAsync(n => n.UserId == recipient.Id, CT));
        notification.Message.Should().Contain("€ 7,50").And.EndWith(": Pizza");
        notification.LinkUri.Should().Be("/orders/transfer");

        var recipientClient = await LoginAsync(recipient);
        var list = await ReadJsonAsync<JsonElement>(await recipientClient.GetAsync(Url, CT));
        list.GetProperty("totalCount").GetInt32().Should().Be(1);
        var item = list.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("incoming").GetBoolean().Should().BeTrue();
        item.GetProperty("senderId").GetString().Should().Be(sender.Id);
        item.GetProperty("message").GetString().Should().Be("Pizza");
    }

    [TestMethod]
    public async Task Send_MoreThanSaldo_Returns409AndChangesNothing_ExactSaldoGoesToZero()
    {
        var (client, sender) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 5m);
        var recipient = await CreateUserAsync(Roles.User);

        var tooMuch = await client.PostAsJsonAsync(Url, new { recipientId = recipient.Id, amount = 5.01m }, CT);
        tooMuch.StatusCode.Should().Be(HttpStatusCode.Conflict, await Describe(tooMuch));
        (await GetSaldoAsync(sender.Id)).Should().Be(5m);
        (await GetSaldoAsync(recipient.Id)).Should().Be(0m);

        var all = await client.PostAsJsonAsync(Url, new { recipientId = recipient.Id, amount = 5m }, CT);
        all.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(all));
        (await GetSaldoAsync(sender.Id)).Should().Be(0m);
        (await GetSaldoAsync(recipient.Id)).Should().Be(5m);
    }

    [TestMethod]
    public async Task Send_WithNegativeSaldo_Returns409()
    {
        var (client, sender) = await CreateAuthenticatedClientAsync(Roles.User, saldo: -3m);
        var recipient = await CreateUserAsync(Roles.User);

        var response = await client.PostAsJsonAsync(Url, new { recipientId = recipient.Id, amount = 1m }, CT);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetSaldoAsync(sender.Id)).Should().Be(-3m);
    }

    [TestMethod]
    public async Task Send_ConcurrentRequests_NeverSpendMoreThanTheSaldo()
    {
        var (client, sender) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var recipient = await CreateUserAsync(Roles.User);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => client.PostAsJsonAsync(Url, new { recipientId = recipient.Id, amount = 3m }, CT)));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(3);
        responses.Where(r => r.StatusCode != HttpStatusCode.OK).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);
        (await GetSaldoAsync(sender.Id)).Should().Be(1m);
        (await GetSaldoAsync(recipient.Id)).Should().Be(9m);
        (await WithDbAsync(db => db.SaldoTransfer.CountAsync(t => t.SenderId == sender.Id, CT))).Should().Be(3);
    }

    [TestMethod]
    public async Task Send_SameIdempotencyKey_SendsOnce_DifferentRequest409()
    {
        var (client, sender) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var recipient = await CreateUserAsync(Roles.User);
        var key = Guid.NewGuid().ToString();

        async Task<HttpResponseMessage> Send(decimal amount)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Url)
            {
                Content = JsonContent.Create(new { recipientId = recipient.Id, amount })
            };
            request.Headers.Add("Idempotency-Key", key);
            return await client.SendAsync(request, CT);
        }

        var first = await Send(4m);
        var retry = await Send(4m);
        var other = await Send(5m);

        first.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(first));
        retry.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(retry));
        (await ReadJsonAsync<JsonElement>(retry)).GetProperty("id").GetGuid()
            .Should().Be((await ReadJsonAsync<JsonElement>(first)).GetProperty("id").GetGuid());
        other.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetSaldoAsync(sender.Id)).Should().Be(6m);
        (await GetSaldoAsync(recipient.Id)).Should().Be(4m);
        (await WithDbAsync(db => db.Notification.CountAsync(n => n.UserId == recipient.Id, CT))).Should().Be(1);
    }

    [TestMethod]
    public async Task Send_ToIneligibleOrInvalid_Returns400AndChangesNothing()
    {
        var (client, sender) = await CreateAuthenticatedClientAsync(Roles.User, saldo: 10m);
        var kiosk = await CreateUserAsync(Roles.Kiosk);
        var pending = await CreateUserAsync(Roles.Guest);
        var reviewer = await CreateUserAsync(Roles.Reviewer);
        var archived = await CreateUserAsync(Roles.User);
        await WithDbAsync(async db =>
        {
            await db.Users.Where(u => u.Id == archived.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.ArchivedOn, DateTime.UtcNow), CT);
            await db.UserRoles.Where(r => r.UserId == archived.Id).ExecuteDeleteAsync(CT);
            return 0;
        });
        var member = await CreateUserAsync(Roles.User);

        foreach (var id in new[] { kiosk.Id, pending.Id, reviewer.Id, archived.Id, sender.Id, "does-not-exist" })
        {
            var response = await client.PostAsJsonAsync(Url, new { recipientId = id, amount = 1m }, CT);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, id);
        }
        foreach (var amount in new[] { 0m, -1m, 1.005m, 1001m })
        {
            var response = await client.PostAsJsonAsync(Url, new { recipientId = member.Id, amount }, CT);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, amount.ToString());
        }
        (await client.PostAsJsonAsync(Url, new { recipientId = member.Id, amount = 1m, message = new string('x', SaldoTransfer.MaxMessageLength + 1) }, CT))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var empty = new HttpRequestMessage(HttpMethod.Post, Url) { Content = new StringContent("", System.Text.Encoding.UTF8, "application/json") };
        (await client.SendAsync(empty, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var longKey = new HttpRequestMessage(HttpMethod.Post, Url) { Content = JsonContent.Create(new { recipientId = member.Id, amount = 1m }) };
        longKey.Headers.Add("Idempotency-Key", new string('k', 101));
        (await client.SendAsync(longKey, CT)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await GetSaldoAsync(sender.Id)).Should().Be(10m);
    }

    [TestMethod]
    public async Task Recipients_ListsMembersButNotYourselfOrNonMembers()
    {
        var (client, sender) = await CreateAuthenticatedClientAsync(Roles.User);
        var member = await CreateUserAsync(Roles.User);
        var kiosk = await CreateUserAsync(Roles.Kiosk);

        var response = await client.GetAsync($"{Url}/recipients", CT);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await Describe(response));
        var ids = (await ReadJsonAsync<JsonElement>(response)).EnumerateArray().Select(r => r.GetProperty("id").GetString()).ToList();
        ids.Should().Contain(member.Id).And.NotContain(sender.Id).And.NotContain(kiosk.Id);
    }

    [TestMethod]
    public async Task Reviewer_CanReadButNotSend()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.Reviewer, saldo: 10m);
        var member = await CreateUserAsync(Roles.User);

        (await client.GetAsync(Url, CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"{Url}/recipients", CT)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync(Url, new { recipientId = member.Id, amount = 1m }, CT)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await GetSaldoAsync(member.Id)).Should().Be(0m);
    }
}
