using System.Net;
using AwesomeAssertions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Infrastructure.Api;
using SSSKL.Mobile.Test.Util;

namespace SSSKL.Mobile.Test.Infrastructure.Api;

[TestClass]
public class SssklApiClientTests
{
    public TestContext TestContext { get; set; } = null!;

    private readonly List<HttpClient> _clients = [];

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }

    private SssklApiClient CreateSut(StubHttpHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") };
        _clients.Add(http);
        return new SssklApiClient(http);
    }

    [TestMethod]
    [DataRow(SaldoHistoryFilter.All, "all")]
    [DataRow(SaldoHistoryFilter.Orders, "orders")]
    [DataRow(SaldoHistoryFilter.TopUps, "topups")]
    [DataRow(SaldoHistoryFilter.Transfers, "transfers")]
    public async Task GetSaldoHistoryAsync_SendsThePageAndFilter(SaldoHistoryFilter filter, string expected)
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""{"items":[],"totalCount":0,"currentSaldo":5}"""));

        // Act
        var page = await CreateSut(handler).GetSaldoHistoryAsync(20, 10, filter, TestContext.CancellationToken);

        // Assert
        page.CurrentSaldo.Should().Be(5);
        handler.Requests.Single().Request.RequestUri.Should()
            .Be($"https://api.test/api/v1/SaldoHistory?skip=20&take=10&filter={expected}");
    }

    [TestMethod]
    public async Task GetYearInReviewStatusAsync_ReadsTheStatus()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""{"available":true,"year":2026,"liveOn":"2026-12-20","isPreview":false}"""));

        // Act
        var status = await CreateSut(handler).GetYearInReviewStatusAsync(TestContext.CancellationToken);

        // Assert
        status.Should().BeEquivalentTo(new YearInReviewStatus { Available = true, Year = 2026, LiveOn = "2026-12-20" });
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/YearInReview");
    }

    [TestMethod]
    [DataRow(HttpStatusCode.NoContent)]
    [DataRow(HttpStatusCode.NotFound)]
    public async Task GetGlobalSettingAsync_UnsetSetting_ReturnsNull(HttpStatusCode status)
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(status));

        // Act
        var result = await CreateSut(handler).GetGlobalSettingAsync("WhatsNewContent", TestContext.CancellationToken);

        // Assert
        result.Should().BeNull();
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/GlobalSettings/WhatsNewContent");
    }

    [TestMethod]
    public async Task GetGlobalSettingAsync_EmptyOkBody_ReturnsNull()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) });

        // Act
        var result = await CreateSut(handler).GetGlobalSettingAsync("WhatsNewContent", TestContext.CancellationToken);

        // Assert
        result.Should().BeNull();
    }

    [TestMethod]
    public async Task GetGlobalSettingAsync_Set_ReturnsSetting()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) =>
            StubHttpHandler.Json("""{"key":"WhatsNewContent","value":"<p>Nieuw</p>","updatedOn":"2026-11-01T10:00:00Z"}"""));

        // Act
        var result = await CreateSut(handler).GetGlobalSettingAsync("WhatsNewContent", TestContext.CancellationToken);

        // Assert
        result.Should().NotBeNull();
        result!.Value.Should().Be("<p>Nieuw</p>");
        result.UpdatedOn.Should().Be("2026-11-01T10:00:00Z");
    }

    [TestMethod]
    public async Task GetGlobalSettingAsync_ServerError_Throws()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.InternalServerError));

        // Act
        var act = () => CreateSut(handler).GetGlobalSettingAsync("WhatsNewContent", TestContext.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ApiException>();
    }

    [TestMethod]
    public async Task UpdateMeAsync_PutsTheChanges()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.NoContent));

        // Act
        await CreateSut(handler).UpdateMeAsync(new SelfUpdate("Jan", null, "06"), TestContext.CancellationToken);

        // Assert
        var (request, body) = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Put);
        request.RequestUri.Should().Be("https://api.test/api/v1/ApplicationUser/me");
        body.Should().Be("""{"name":"Jan","surname":null,"phoneNumber":"06","description":null}""");
    }

    [TestMethod]
    public async Task UpdateMeAsync_Error_Throws()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.BadRequest));

        // Act
        var act = () => CreateSut(handler).UpdateMeAsync(new SelfUpdate("Jan", null, null), TestContext.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ApiException>();
    }

    [TestMethod]
    public async Task GetTwoFactorStatusAsync_PostsAnEmptyRequest()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""{"sharedKey":"K","isTwoFactorEnabled":true}"""));

        // Act
        var result = await CreateSut(handler).GetTwoFactorStatusAsync(TestContext.CancellationToken);

        // Assert
        result.IsTwoFactorEnabled.Should().BeTrue();
        var (request, body) = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be("https://api.test/api/v1/identity/manage/2fa");
        body.Should().Be("{}");
    }

    [TestMethod]
    public async Task GetUnreadNotificationCountAsync_ReadsTheNumber()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("4"));

        // Act & Assert
        (await CreateSut(handler).GetUnreadNotificationCountAsync(TestContext.CancellationToken)).Should().Be(4);
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Notifications/unread-count");
    }

    [TestMethod]
    [DataRow(HttpStatusCode.OK, true)]
    [DataRow(HttpStatusCode.Forbidden, false)]
    [DataRow(HttpStatusCode.InternalServerError, true)]
    public async Task CanAccessQuotesAsync_OnlyForbiddenHidesQuotes(HttpStatusCode status, bool expected)
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(status));

        // Act & Assert
        (await CreateSut(handler).CanAccessQuotesAsync(TestContext.CancellationToken)).Should().Be(expected);
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Quote?skip=0&take=1");
    }

    [TestMethod]
    public async Task GetNotificationsAsync_GetsThePage()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            $$"""[{"id":"{{id}}","userId":"u1","title":"Nieuwe quote","message":"Jan heeft je getagd","isRead":false,"linkUri":"/quotes","createdOn":"2026-11-11T09:30:00"}]"""));

        // Act
        var result = await CreateSut(handler).GetNotificationsAsync(20, 20, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Notifications?unreadOnly=false&skip=20&take=20");
        result.Should().ContainSingle().Which.Should().BeEquivalentTo(new NotificationItem
        {
            Id = id, Title = "Nieuwe quote", Message = "Jan heeft je getagd", IsRead = false, LinkUri = "/quotes",
            CreatedOn = new DateTime(2026, 11, 11, 9, 30, 0)
        });
    }

    [TestMethod]
    public async Task SubmitOrderAsync_SendsTheIdempotencyKey()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""{"orderIds":[],"undoUntil":"2026-11-11T09:30:00Z"}"""));
        var order = new OrderSubmit([Guid.NewGuid()], [Guid.NewGuid()], 1, false);

        // Act
        await CreateSut(handler).SubmitOrderAsync(order, "key-1", TestContext.CancellationToken);

        // Assert
        var (request, body) = handler.Requests.Single();
        request.Headers.GetValues("Idempotency-Key").Should().Equal("key-1");
        body.Should().Contain("\"amount\":1");
    }

    [TestMethod]
    public async Task ProblemDetail_IsTheErrorMessage()
    {
        // Arrange: the API puts a message for the user in "detail" (e.g. a 409).
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            """{"title":"Conflict","status":409,"detail":"Onvoldoende saldo: Jan zou onder het minimum komen."}""", HttpStatusCode.Conflict));
        var order = new OrderSubmit([Guid.NewGuid()], [Guid.NewGuid()], 1, false);

        // Act
        var act = () => CreateSut(handler).SubmitOrderAsync(order, null, TestContext.CancellationToken);

        // Assert
        var error = (await act.Should().ThrowAsync<ApiException>()).Which;
        error.StatusCode.Should().Be(HttpStatusCode.Conflict);
        error.Message.Should().Be("Onvoldoende saldo: Jan zou onder het minimum komen.");
        error.Code.Should().BeNull();
        handler.Requests.Single().Request.Headers.Contains("Idempotency-Key").Should().BeFalse();
    }

    [TestMethod]
    public async Task ProblemCode_IsKeptForTheCaller()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            """{"title":"Conflict","status":409,"detail":"Onvoldoende saldo.","code":"minimum_saldo"}""", HttpStatusCode.Conflict));
        var order = new OrderSubmit([Guid.NewGuid()], [Guid.NewGuid()], 1, false);

        // Act
        var act = () => CreateSut(handler).SubmitOrderAsync(order, null, TestContext.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<ApiException>()).Which.Code.Should().Be(ApiException.MinimumSaldo);
    }

    [TestMethod]
    public async Task GetTopUpInstructions_ReadsThem()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            """{"configured":true,"text":"Naam erbij","iban":"NL91 ABNA 0417 1643 00","accountName":"Wilo","paymentLink":"https://bunq.me/wilo","showQr":true}"""));

        // Act
        var result = await CreateSut(handler).GetTopUpInstructionsAsync(TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri!.AbsolutePath.Should().EndWith("api/v1/TopUp/instructions");
        result.Should().Match<TopUpInstructions>(i => i.Configured && i.Iban == "NL91 ABNA 0417 1643 00" && i.PaymentLink == "https://bunq.me/wilo");
    }

    [TestMethod]
    public async Task RequestOrderCorrectionAsync_PostsTheReason()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("{}"));

        // Act
        await CreateSut(handler).RequestOrderCorrectionAsync(id, "Niet besteld", TestContext.CancellationToken);

        // Assert
        var (request, body) = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be($"https://api.test/api/v1/Order/{id}/correction");
        body.Should().Be("""{"reason":"Niet besteld"}""");
    }

    [TestMethod]
    public async Task GetPersonalOrdersAsync_ReadsCanDeleteAndTheCorrectionStatus()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            """{"items":[{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","productName":"Bier","amount":1,"paid":2,"createdOn":"2026-11-11T09:30:00","canDelete":false,"correctionStatus":"Pending"}],"totalCount":1}"""));

        // Act
        var page = await CreateSut(handler).GetPersonalOrdersAsync(0, 20, TestContext.CancellationToken);

        // Assert
        page.Items.Single().Should().Match<OrderItem>(o => o.CanDelete == false && o.CorrectionStatus == "Pending");
    }

    [TestMethod]
    public async Task MarkNotificationReadAsync_PostsToTheNotification()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.OK));

        // Act
        await CreateSut(handler).MarkNotificationReadAsync(id, TestContext.CancellationToken);

        // Assert
        var request = handler.Requests.Single().Request;
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be($"https://api.test/api/v1/Notifications/{id}/read");
    }

    [TestMethod]
    public async Task MarkAllNotificationsReadAsync_Error_Throws()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.InternalServerError));

        // Act
        var act = () => CreateSut(handler).MarkAllNotificationsReadAsync(TestContext.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<ApiException>();
        var request = handler.Requests.Single().Request;
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be("https://api.test/api/v1/Notifications/read-all");
    }

    [TestMethod]
    public async Task GetPersonalOrdersAsync_ReadsThePage()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            $$"""{"items":[{"id":"{{id}}","createdOn":"2026-11-11T09:30:00","productName":"Bier","amount":2,"paid":3.0,"userFullName":"Jan"}],"totalCount":41}"""));

        // Act
        var page = await CreateSut(handler).GetPersonalOrdersAsync(20, 20, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Order/personal?skip=20&take=20");
        page.TotalCount.Should().Be(41);
        page.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new OrderItem
        {
            Id = id, CreatedOn = new DateTime(2026, 11, 11, 9, 30, 0), ProductName = "Bier", Amount = 2, Paid = 3.0m
        });
    }

    [TestMethod]
    public async Task DeleteOrderAsync_DeletesIt()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.NoContent));

        // Act
        await CreateSut(handler).DeleteOrderAsync(id, TestContext.CancellationToken);

        // Assert
        var request = handler.Requests.Single().Request;
        request.Method.Should().Be(HttpMethod.Delete);
        request.RequestUri.Should().Be($"https://api.test/api/v1/Order/{id}");
    }

    [TestMethod]
    [DataRow(LeaderboardPeriod.Last12Hours, "12hour/")]
    [DataRow(LeaderboardPeriod.Month, "monthly/")]
    [DataRow(LeaderboardPeriod.AllTime, "")]
    public async Task GetLeaderboardAsync_UsesThePeriodsRoute(LeaderboardPeriod period, string route)
    {
        // Arrange
        var product = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            """[{"position":1,"fullName":"Jan","productName":"Bier","amount":12,"userId":"u1"}]"""));

        // Act
        var entries = await CreateSut(handler).GetLeaderboardAsync(product, period, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be($"https://api.test/api/v1/Leaderboard/{route}{product}");
        entries.Should().ContainSingle().Which.Amount.Should().Be(12);
    }

    [TestMethod]
    public async Task RecalculateStatsAsync_TooSoon_ThrowsWith429()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.TooManyRequests));

        // Act
        var act = () => CreateSut(handler).RecalculateStatsAsync("u1", TestContext.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<ApiException>()).Which.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var request = handler.Requests.Single().Request;
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be("https://api.test/api/v1/ApplicationUser/u1/stats/recalculate");
    }

    [TestMethod]
    public async Task GetAchievementListingAsync_ReadsTheListing()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            """[{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","name":"Dorstig","description":"10 bier","dateAdded":null,"imageUrl":null,"completed":false,"tier":"Gold","parentAchievementId":null,"parentAchievementName":null}]"""));

        // Act
        var listing = await CreateSut(handler).GetAchievementListingAsync("u 1", TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri!.AbsoluteUri.Should().Be("https://api.test/api/v1/Achievement/all-for-user/u%201");
        listing.Should().ContainSingle().Which.Tier.Should().Be("Gold");
    }

    [TestMethod]
    public async Task GetProductsAsync_GetsAllProducts()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""[{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","name":"Bier","price":1.5,"stock":3,"enableLeaderboard":true}]"""));

        // Act
        var products = await CreateSut(handler).GetProductsAsync(TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Product?all=true");
        products.Should().ContainSingle().Which.EnableLeaderboard.Should().BeTrue();
    }

    [TestMethod]
    public async Task GetEventAsync_ReadsTheEvent()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json($$"""
            {"id":"{{id}}","title":"Kamp","description":"<p>Hoi</p>","startDateTime":"2026-07-01T10:00:00","endDateTime":"2026-07-01T12:00:00",
             "creatorName":"jan","creatorId":"u1","acceptedUsers":[{"userId":"u2","userName":"anna","profilePictureUrl":null}],"declinedUsers":[],
             "userResponse":"Accepted","locationName":"Clubhuis","latitude":52.1,"longitude":5.1,"requiredRoles":["Leiding"]}
            """));

        // Act
        var item = await CreateSut(handler).GetEventAsync(id, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be($"https://api.test/api/v1/Events/{id}");
        item.UserResponse.Should().Be(EventResponse.Accepted);
        item.AcceptedUsers.Should().ContainSingle().Which.UserName.Should().Be("anna");
        item.RequiredRoles.Should().Equal("Leiding");
    }

    [TestMethod]
    public async Task GetEventsAsync_PassesFutureOnly()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""{"items":[],"totalCount":0}"""));

        // Act
        await CreateSut(handler).GetEventsAsync(20, 20, futureOnly: true, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Events?skip=20&take=20&futureOnly=true");
    }

    [TestMethod]
    public async Task RespondToEventAsync_PostsTheStatusAsString()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.OK));

        // Act
        await CreateSut(handler).RespondToEventAsync(id, EventResponse.Declined, TestContext.CancellationToken);

        // Assert
        var (request, body) = handler.Requests.Single();
        request.RequestUri.Should().Be($"https://api.test/api/v1/Events/{id}/rsvp");
        body.Should().Be("""{"status":"Declined"}""");
    }

    [TestMethod]
    public async Task ToggleQuoteVoteAsync_ReturnsWhetherYouVoted()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("true"));

        // Act
        var voted = await CreateSut(handler).ToggleQuoteVoteAsync(id, TestContext.CancellationToken);

        // Assert
        voted.Should().BeTrue();
        handler.Requests.Single().Request.RequestUri.Should().Be($"https://api.test/api/v1/Quote/{id}/vote");
    }

    [TestMethod]
    public async Task Reactions_GetToggleAndDelete()
    {
        // Arrange
        var target = Guid.NewGuid();
        var handler = new StubHttpHandler((request, _) => request.Method == HttpMethod.Get
            ? StubHttpHandler.Json("""[{"id":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","userId":"u1","userName":"jan","content":"Hoi","targetId":"6f9619ff-8b86-d011-b42d-00cf4fc964ff","targetType":"Event","createdOn":"2026-07-01T10:00:00","reactions":[]}]""")
            : StubHttpHandler.Status(HttpStatusCode.OK));
        var sut = CreateSut(handler);

        // Act
        var reactions = await sut.GetReactionsAsync(target, ReactionTarget.Event, TestContext.CancellationToken);
        await sut.ToggleReactionAsync(new ToggleReaction(target, ReactionTarget.Quote, "👍"), TestContext.CancellationToken);
        await sut.DeleteReactionAsync(target, TestContext.CancellationToken);

        // Assert
        reactions.Should().ContainSingle().Which.Content.Should().Be("Hoi");
        handler.Requests[0].Request.RequestUri.Should().Be($"https://api.test/api/v1/Reactions/{target}/Event");
        handler.Requests[1].Request.RequestUri.Should().Be("https://api.test/api/v1/Reactions/toggle");
        handler.Requests[1].Body.Should().Be($$"""{"targetId":"{{target}}","targetType":"Quote","content":"\uD83D\uDC4D"}""");
        handler.Requests[2].Request.Method.Should().Be(HttpMethod.Delete);
    }

    [TestMethod]
    public async Task RegisterDeviceAsync_PostsTokenAndPlatform()
    {
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.NoContent));

        await CreateSut(handler).RegisterDeviceAsync(new DeviceRegistration("tok", "Android"), TestContext.CancellationToken);

        var (request, body) = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be("https://api.test/api/v1/Notifications/devices");
        body.Should().Be("{\"token\":\"tok\",\"platform\":\"Android\"}");
    }

    [TestMethod]
    public async Task UnregisterDeviceAsync_PostsToken()
    {
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.NoContent));

        await CreateSut(handler).UnregisterDeviceAsync("tok", TestContext.CancellationToken);

        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Notifications/devices/unregister");
        handler.Requests.Single().Body.Should().Be("{\"token\":\"tok\"}");
    }

    [TestMethod]
    public async Task NotificationPreferences_ReadAndUpdate()
    {
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("[{\"type\":\"Orders\",\"pushEnabled\":false},{\"type\":\"Future\",\"pushEnabled\":true}]"));
        var sut = CreateSut(handler);

        var read = await sut.GetNotificationPreferencesAsync(TestContext.CancellationToken);
        var updated = await sut.UpdateNotificationPreferencesAsync([new NotificationPreference("Orders", false)], TestContext.CancellationToken);

        read.Should().Equal(new NotificationPreference("Orders", false), new NotificationPreference("Future", true));
        updated.Should().HaveCount(2);
        handler.Requests[1].Request.Method.Should().Be(HttpMethod.Put);
        handler.Requests[1].Body.Should().Be("[{\"type\":\"Orders\",\"pushEnabled\":false}]");
    }

    private static readonly OrderSubmit AnOrder = new([Guid.NewGuid()], [Guid.NewGuid()], 1, false);

    [TestMethod]
    [DataRow("")]
    [DataRow("not json")]
    public async Task SubmitOrderAsync_NoUsableBody_ReturnsNull(string body)
    {
        // Arrange: older APIs answer 200 without a body.
        var handler = new StubHttpHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });

        // Act
        var result = await CreateSut(handler).SubmitOrderAsync(AnOrder, cancellationToken: TestContext.CancellationToken);

        // Assert
        result.Should().BeNull();
    }

    [TestMethod]
    public async Task SubmitOrderAsync_Placed_ReturnsTheUndoDetails()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json($$"""{"orderIds":["{{id}}"],"undoUntil":"2026-12-06T20:02:00Z"}"""));

        // Act
        var result = await CreateSut(handler).SubmitOrderAsync(AnOrder, cancellationToken: TestContext.CancellationToken);

        // Assert
        result!.OrderIds.Should().Equal(id);
        result.UndoUntil.Should().Be(new DateTime(2026, 12, 6, 20, 2, 0, DateTimeKind.Utc));
    }

    [TestMethod]
    public async Task UndoOrdersAsync_PostsTheIds()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.NoContent));

        // Act
        await CreateSut(handler).UndoOrdersAsync([id], TestContext.CancellationToken);

        // Assert
        var (request, body) = handler.Requests.Single();
        request.RequestUri.Should().Be("https://api.test/api/v1/Order/undo");
        body.Should().Contain(id.ToString());
    }

    [TestMethod]
    public async Task GetMonthlySpendingAsync_ReadsTheMonths()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json(
            """[{"year":2026,"month":12,"total":4.5,"amount":3,"products":[{"productName":"Bier","amount":3,"total":4.5}]}]"""));

        // Act
        var result = await CreateSut(handler).GetMonthlySpendingAsync(12, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Order/personal/monthly?months=12");
        result.Should().ContainSingle().Which.Products.Should().ContainSingle().Which.Should().Be(new ProductSpending("Bier", 3, 4.5m));
    }

    [TestMethod]
    public async Task GetCalendarFeedAsync_ReadsThePath()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""{"path":"/api/v1/Events/calendar/abc.ics"}"""));

        // Act
        var result = await CreateSut(handler).GetCalendarFeedAsync(TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be("https://api.test/api/v1/Events/calendar/feed");
        result.Path.Should().Be("/api/v1/Events/calendar/abc.ics");
    }

    [TestMethod]
    public async Task CreateEventAsync_PostsTheFormAndReturnsTheEvent()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json($$"""{"id":"{{id}}","title":"Kamp"}""", HttpStatusCode.Created));
        var save = new EventSave
        {
            Title = "Kamp", Description = "<p>Leuk</p>",
            StartDateTime = new DateTime(2026, 11, 18, 19, 0, 0, DateTimeKind.Utc), EndDateTime = new DateTime(2026, 11, 18, 22, 0, 0, DateTimeKind.Utc),
            MaxAttendees = 12, LocationName = "Clubhuis", Latitude = 52.0907, Longitude = 5.1214,
            RequiredRoles = ["Leiding"], OrganiserIds = ["me", "co"]
        };

        // Act
        var created = await CreateSut(handler).CreateEventAsync(save, TestContext.CancellationToken);

        // Assert
        created.Id.Should().Be(id);
        var (request, body) = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Post);
        request.RequestUri.Should().Be("https://api.test/api/v1/Events");
        request.Content!.Headers.ContentType!.MediaType.Should().Be("multipart/form-data");
        body.Should().Contain("name=Title").And.Contain("Kamp")
            .And.Contain("2026-11-18T19:00:00.000Z").And.Contain("name=MaxAttendees").And.Contain("12")
            .And.Contain("52.0907").And.Contain("5.1214")
            .And.Contain("name=\"RequiredRoles[0]\"").And.Contain("name=\"OrganiserIds[1]\"")
            .And.NotContain("ResponseDeadline").And.NotContain("PollId");
    }

    [TestMethod]
    public async Task CreateEventAsync_FromAPoll_SendsThePollId()
    {
        // Arrange
        var pollId = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json($$"""{"id":"{{Guid.NewGuid()}}","title":"Kamp"}""", HttpStatusCode.Created));
        var save = new EventSave
        {
            Title = "Kamp", Description = "<p>Leuk</p>", PollId = pollId,
            StartDateTime = new DateTime(2026, 11, 18, 19, 0, 0, DateTimeKind.Utc), EndDateTime = new DateTime(2026, 11, 18, 22, 0, 0, DateTimeKind.Utc)
        };

        // Act
        await CreateSut(handler).CreateEventAsync(save, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Body.Should().Contain("name=PollId").And.Contain(pollId.ToString());
    }

    [TestMethod]
    public async Task SaldoTransferCalls_UseTheirRoutesHeaderAndBody()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((request, _) => request.Method == HttpMethod.Post
            ? StubHttpHandler.Json($$"""{"id":"{{id}}","amount":2.5,"senderId":"me","senderName":"Ik","recipientId":"b","recipientName":"Bram","incoming":false}""")
            : request.RequestUri!.AbsolutePath.EndsWith("/recipients", StringComparison.Ordinal)
                ? StubHttpHandler.Json("""[{"id":"b","fullName":"Bram"}]""")
                : StubHttpHandler.Json($$"""{"items":[{"id":"{{id}}","amount":1,"senderName":"Anna","incoming":true,"message":"Pizza"}],"totalCount":1}"""));
        var sut = CreateSut(handler);

        // Act
        var sent = await sut.SendSaldoAsync(new SaldoTransferCreate { RecipientId = "b", Amount = 2.5m, Message = "Bedankt" }, "key-1",
            TestContext.CancellationToken);
        var recipients = await sut.GetSaldoTransferRecipientsAsync(TestContext.CancellationToken);
        var page = await sut.GetSaldoTransfersAsync(0, 20, TestContext.CancellationToken);

        // Assert
        var requests = handler.Requests.ToList();
        requests[0].Request.RequestUri.Should().Be("https://api.test/api/v1/SaldoTransfer");
        requests[0].Request.Headers.GetValues("Idempotency-Key").Should().Equal("key-1");
        requests[0].Body.Should().Be("""{"recipientId":"b","amount":2.5,"message":"Bedankt"}""");
        sent.Id.Should().Be(id);
        sent.RecipientName.Should().Be("Bram");
        requests[1].Request.RequestUri.Should().Be("https://api.test/api/v1/SaldoTransfer/recipients");
        recipients.Should().ContainSingle().Which.FullName.Should().Be("Bram");
        requests[2].Request.RequestUri.Should().Be("https://api.test/api/v1/SaldoTransfer?skip=0&take=20");
        page.Items.Should().ContainSingle().Which.Incoming.Should().BeTrue();
    }

    [TestMethod]
    public async Task GetEventPollAsync_ReadsThePoll()
    {
        // Arrange
        var id = Guid.NewGuid();
        var option = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json($$"""
            {"id":"{{id}}","title":"Kerstdiner","description":"","creatorId":"u1","creatorName":"Jan","deadline":"2026-12-01T18:00:00Z",
             "isClosed":false,"votingClosed":false,"canManage":true,"hasAnswered":true,"respondentCount":3,"requiredRoles":[],
             "options":[{"id":"{{option}}","startDateTime":"2026-12-19T18:00:00Z","endDateTime":null,"yesCount":2,"maybeCount":1,"noCount":0,
               "yesUsers":[{"userId":"u2","userName":"Anna","profilePictureUrl":null}],"maybeUsers":[],"noUsers":[],"userAnswer":"Maybe"}]}
            """));

        // Act
        var poll = await CreateSut(handler).GetEventPollAsync(id, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri.Should().Be($"https://api.test/api/v1/EventPolls/{id}");
        poll.CanManage.Should().BeTrue();
        poll.RespondentCount.Should().Be(3);
        poll.Options.Should().ContainSingle().Which.UserAnswer.Should().Be(EventPollAnswer.Maybe);
        poll.Options[0].YesUsers.Should().ContainSingle().Which.UserName.Should().Be("Anna");
    }

    [TestMethod]
    public async Task EventPollCalls_UseTheirRoutesAndBodies()
    {
        // Arrange
        var id = Guid.NewGuid();
        var option = Guid.NewGuid();
        var handler = new StubHttpHandler((request, _) => request.RequestUri!.Query.Contains("skip")
            ? StubHttpHandler.Json("""{"items":[],"totalCount":0}""")
            : StubHttpHandler.Json($$"""{"id":"{{id}}","title":"Kerstdiner"}"""));
        var sut = CreateSut(handler);

        // Act
        await sut.AnswerEventPollAsync(id, option, EventPollAnswer.No, TestContext.CancellationToken);
        await sut.CloseEventPollAsync(id, option, TestContext.CancellationToken);
        await sut.GetEventPollsAsync(0, 20, TestContext.CancellationToken);
        await sut.DeleteEventPollAsync(id, TestContext.CancellationToken);

        // Assert
        var requests = handler.Requests.ToList();
        requests[0].Request.Method.Should().Be(HttpMethod.Put);
        requests[0].Request.RequestUri.Should().Be($"https://api.test/api/v1/EventPolls/{id}/options/{option}/answer");
        requests[0].Body.Should().Be("""{"answer":"No"}""");
        requests[1].Request.RequestUri.Should().Be($"https://api.test/api/v1/EventPolls/{id}/close");
        requests[1].Body.Should().Be($$"""{"optionId":"{{option}}"}""");
        requests[2].Request.RequestUri.Should().Be("https://api.test/api/v1/EventPolls?skip=0&take=20");
        requests[3].Request.Method.Should().Be(HttpMethod.Delete);
    }

    [TestMethod]
    public async Task UpdateEventAsync_PutsTheForm()
    {
        // Arrange
        var id = Guid.NewGuid();
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Status(HttpStatusCode.NoContent));
        var save = new EventSave
        {
            Title = "Kamp", Description = "<p>Leuk</p>",
            StartDateTime = new DateTime(2026, 11, 18, 19, 0, 0, DateTimeKind.Utc), EndDateTime = new DateTime(2026, 11, 18, 22, 0, 0, DateTimeKind.Utc),
            ResponseDeadline = new DateTime(2026, 11, 17, 12, 0, 0, DateTimeKind.Utc)
        };

        // Act
        await CreateSut(handler).UpdateEventAsync(id, save, TestContext.CancellationToken);

        // Assert
        var (request, body) = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Put);
        request.RequestUri.Should().Be($"https://api.test/api/v1/Events/{id}");
        body.Should().Contain("2026-11-17T12:00:00.000Z").And.NotContain("LocationName").And.NotContain("Latitude");
    }

    [TestMethod]
    public async Task SearchPlacesAsync_EscapesTheQuery()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""[{"name":"Clubhuis","address":"Utrecht","latitude":52.1,"longitude":5.1}]"""));

        // Act
        var places = await CreateSut(handler).SearchPlacesAsync("De Wilo & co", TestContext.CancellationToken);

        // Assert
        places.Should().Equal(new PlaceResult("Clubhuis", "Utrecht", 52.1, 5.1));
        handler.Requests.Single().Request.RequestUri!.AbsoluteUri.Should().Be("https://api.test/api/v1/Events/places?query=De%20Wilo%20%26%20co");
    }

    [TestMethod]
    public async Task SearchAsync_EscapesTheQuery_AndReadsTheGroups()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""
            {"query":"jan & co","members":[{"id":"u1","userName":"jan","fullName":"Jan J","profilePictureUrl":null}],
             "events":[{"id":"8d0f2f2e-8f5e-4a8e-9c69-2b1f3f0c7a11","title":"Feest","startDateTime":"2027-01-01T18:00:00Z","endDateTime":"2027-01-01T20:00:00Z","locationName":null}],
             "quotes":[],"products":[{"id":"5b7c6a1e-1d2f-4c1a-9a43-0e7f2a5b9c22","name":"Cola","price":1.5}]}
            """));

        // Act
        var results = await CreateSut(handler).SearchAsync("jan & co", 5, TestContext.CancellationToken);

        // Assert
        handler.Requests.Single().Request.RequestUri!.AbsoluteUri.Should().Be("https://api.test/api/v1/search?q=jan%20%26%20co&take=5");
        results.Members.Should().Equal(new SearchMember("u1", "jan", "Jan J", null));
        results.Events.Single().Title.Should().Be("Feest");
        results.Quotes.Should().BeEmpty();
        results.Products.Single().Price.Should().Be(1.5m);
    }

    [TestMethod]
    public async Task GetRolesAsync_ReadsTheRoles()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("""[{"id":"1","name":"Leiding"}]"""));

        // Act
        var roles = await CreateSut(handler).GetRolesAsync(TestContext.CancellationToken);

        // Assert
        roles.Should().Equal(new RoleItem("1", "Leiding"));
    }

    private const string WishJson = """{"id":"6f1c1c39-2d0c-4a43-9c55-0d1b1b0e7c11","name":"Club-Mate","note":null,"createdOn":"2026-12-21T12:00:00","createdById":"u1","createdByName":"Anna","status":"open","statusChangedOn":null,"voteCount":3,"hasVoted":true,"canDelete":true}""";

    [TestMethod]
    public async Task ProductWishes_UseTheirEndpoints()
    {
        // Arrange
        var id = Guid.Parse("6f1c1c39-2d0c-4a43-9c55-0d1b1b0e7c11");
        var handler = new StubHttpHandler((request, _) => request.Method == HttpMethod.Get
            ? StubHttpHandler.Json($$"""{"items":[{{WishJson}}],"canManage":true}""")
            : request.Method == HttpMethod.Delete ? StubHttpHandler.Status(HttpStatusCode.NoContent) : StubHttpHandler.Json(WishJson));
        var sut = CreateSut(handler);
        var ct = TestContext.CancellationToken;

        // Act
        var list = await sut.GetProductWishesAsync("all", ct);
        var created = await sut.CreateProductWishAsync(new ProductWishCreate { Name = "Club-Mate", Note = "Koud" }, ct);
        var voted = await sut.ToggleProductWishVoteAsync(id, ct);
        var changed = await sut.SetProductWishStatusAsync(id, ProductWishStatus.Added, ct);
        await sut.DeleteProductWishAsync(id, ct);

        // Assert
        list.CanManage.Should().BeTrue();
        list.Items.Should().ContainSingle().Which.VoteCount.Should().Be(3);
        created.Name.Should().Be("Club-Mate");
        voted.HasVoted.Should().BeTrue();
        changed.Id.Should().Be(id);
        handler.Requests.Select(r => $"{r.Request.Method} {r.Request.RequestUri!.PathAndQuery}").Should().Equal(
            "GET /api/v1/ProductWish?status=all",
            "POST /api/v1/ProductWish",
            $"POST /api/v1/ProductWish/{id}/vote",
            $"PUT /api/v1/ProductWish/{id}/status",
            $"DELETE /api/v1/ProductWish/{id}");
        handler.Requests[1].Body.Should().Contain("\"name\":\"Club-Mate\"").And.Contain("\"note\":\"Koud\"");
        handler.Requests[3].Body.Should().Contain("\"status\":\"added\"");
    }

    [TestMethod]
    public async Task ProductWishes_ConflictAndEmptyAnswers_Throw()
    {
        // Arrange
        var handler = new StubHttpHandler((request, _) => request.RequestUri!.AbsolutePath.EndsWith("/vote", StringComparison.Ordinal)
            ? StubHttpHandler.Json("null")
            : StubHttpHandler.Json("""{"detail":"Deze wens staat er al: stem erop."}""", HttpStatusCode.Conflict));
        var sut = CreateSut(handler);

        // Act
        var create = () => sut.CreateProductWishAsync(new ProductWishCreate { Name = "Club-Mate" }, TestContext.CancellationToken);
        var vote = () => sut.ToggleProductWishVoteAsync(Guid.NewGuid(), TestContext.CancellationToken);

        // Assert
        (await create.Should().ThrowAsync<ApiException>()).Which.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await vote.Should().ThrowAsync<ApiException>().WithMessage("Empty response");
    }

    [TestMethod]
    public async Task EventAnswersAndBringList_UseTheirEndpoints()
    {
        // Arrange
        var eventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var itemId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        const string item = """{"id":"22222222-2222-2222-2222-222222222222","name":"Chips","claimedBy":{"userId":"me","userName":"Ik","profilePictureUrl":null}}""";
        var handler = new StubHttpHandler((request, _) => request.RequestUri!.AbsolutePath switch
        {
            var p when p.EndsWith("/answer", StringComparison.Ordinal) => StubHttpHandler.Json("""{"id":"11111111-1111-1111-1111-111111111111","title":"Kamp","userAnswer":"Maybe","userNote":"Later"}"""),
            var p when p.EndsWith("/bringlist", StringComparison.Ordinal) && request.Method == HttpMethod.Get =>
                StubHttpHandler.Json($$"""{"items":[{{item}}],"canManage":true}"""),
            _ when request.Method == HttpMethod.Delete && !request.RequestUri.AbsolutePath.EndsWith("/claim", StringComparison.Ordinal) =>
                StubHttpHandler.Status(HttpStatusCode.NoContent),
            _ => StubHttpHandler.Json(item),
        });
        var sut = CreateSut(handler);
        var ct = TestContext.CancellationToken;

        // Act
        var answered = await sut.AnswerEventAsync(eventId, EventAnswer.Maybe, "Later", ct);
        var list = await sut.GetBringListAsync(eventId, ct);
        var added = await sut.AddBringItemAsync(eventId, "Chips", ct);
        var claimed = await sut.ClaimBringItemAsync(eventId, itemId, claim: true, ct);
        await sut.ClaimBringItemAsync(eventId, itemId, claim: false, ct);
        await sut.DeleteBringItemAsync(eventId, itemId, ct);

        // Assert
        answered.UserNote.Should().Be("Later");
        list.CanManage.Should().BeTrue();
        added.Name.Should().Be("Chips");
        claimed.ClaimedBy!.UserId.Should().Be("me");
        handler.Requests.Select(r => $"{r.Request.Method} {r.Request.RequestUri!.PathAndQuery}").Should().Equal(
            $"PUT /api/v1/Events/{eventId}/answer",
            $"GET /api/v1/Events/{eventId}/bringlist",
            $"POST /api/v1/Events/{eventId}/bringlist",
            $"POST /api/v1/Events/{eventId}/bringlist/{itemId}/claim",
            $"DELETE /api/v1/Events/{eventId}/bringlist/{itemId}/claim",
            $"DELETE /api/v1/Events/{eventId}/bringlist/{itemId}");
        handler.Requests[0].Body.Should().Contain("\"answer\":\"maybe\"").And.Contain("\"note\":\"Later\"");
        handler.Requests[2].Body.Should().Contain("\"name\":\"Chips\"");
    }

    [TestMethod]
    public async Task EventPhotos_UseTheirEndpoints()
    {
        // Arrange
        var eventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var photoId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        const string photo = """{"id":"33333333-3333-3333-3333-333333333333","imageUrl":"/api/v1/blob/event/photo/33333333-3333-3333-3333-333333333333","thumbnailUrl":"/t","uploadedById":"me","uploadedByName":"Ik","createdOn":"2026-12-20T19:00:00","canDelete":true}""";
        var handler = new StubHttpHandler((request, _) => request.Method == HttpMethod.Get
            ? StubHttpHandler.Json($$"""{"items":[{{photo}}],"canUpload":true,"maxPhotos":100}""")
            : request.Method == HttpMethod.Delete ? StubHttpHandler.Status(HttpStatusCode.NoContent) : StubHttpHandler.Json(photo));
        var sut = CreateSut(handler);
        var ct = TestContext.CancellationToken;

        // Act
        var list = await sut.GetEventPhotosAsync(eventId, ct);
        var added = await sut.AddEventPhotoAsync(eventId, new Base64FileUpload("kamp.jpg", "image/jpeg", "AQID"), ct);
        await sut.DeleteEventPhotoAsync(eventId, photoId, ct);

        // Assert
        list.Items.Should().ContainSingle().Which.UploadedByName.Should().Be("Ik");
        list.MaxPhotos.Should().Be(100);
        added.CanDelete.Should().BeTrue();
        handler.Requests.Select(r => $"{r.Request.Method} {r.Request.RequestUri!.PathAndQuery}").Should().Equal(
            $"GET /api/v1/Events/{eventId}/photos",
            $"POST /api/v1/Events/{eventId}/photos",
            $"DELETE /api/v1/Events/{eventId}/photos/{photoId}");
        handler.Requests[1].Body.Should().Contain("\"base64Content\":\"AQID\"");
    }

    [TestMethod]
    public async Task DownloadEventPhotos_CopiesTheZip_AndThrowsOnAnError()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var fail = false;
        var handler = new StubHttpHandler((_, _) => fail
            ? StubHttpHandler.Status(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([80, 75, 3, 4]) });
        var sut = CreateSut(handler);
        using var destination = new MemoryStream();

        // Act
        await sut.DownloadEventPhotosAsync(eventId, destination, TestContext.CancellationToken);
        fail = true;
        var act = () => sut.DownloadEventPhotosAsync(eventId, new MemoryStream(), TestContext.CancellationToken);

        // Assert
        destination.ToArray().Should().Equal(80, 75, 3, 4);
        handler.Requests[0].Request.RequestUri!.PathAndQuery.Should().Be($"/api/v1/Events/{eventId}/photos/archive");
        await act.Should().ThrowAsync<ApiException>();
    }

    [TestMethod]
    public async Task EventAnswersAndBringList_EmptyAnswers_Throw()
    {
        // Arrange
        var handler = new StubHttpHandler((_, _) => StubHttpHandler.Json("null"));
        var sut = CreateSut(handler);
        var id = Guid.NewGuid();

        // Act + Assert
        await ((Func<Task>)(() => sut.AnswerEventAsync(id, EventAnswer.Yes, null, TestContext.CancellationToken))).Should().ThrowAsync<ApiException>();
        await ((Func<Task>)(() => sut.AddBringItemAsync(id, "Chips", TestContext.CancellationToken))).Should().ThrowAsync<ApiException>();
        await ((Func<Task>)(() => sut.ClaimBringItemAsync(id, id, true, TestContext.CancellationToken))).Should().ThrowAsync<ApiException>();
    }
}
