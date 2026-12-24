using System.Net.Http.Json;
using System.Net;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Infrastructure.Serialization;

namespace SSSKL.Mobile.Infrastructure.Api;

/// <summary>Typed HttpClient; BaseAddress is the API root and <see cref="Auth.AuthTokenHandler"/> adds the bearer token.</summary>
public sealed class SssklApiClient(HttpClient httpClient) : ISssklApi
{
    public Task<CurrentUser> GetMeAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/ApplicationUser/me", ApiJsonContext.Default.CurrentUser, cancellationToken);

    public Task<OrderInitialize> GetOrderInitializeAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/Order/initialize", ApiJsonContext.Default.OrderInitialize, cancellationToken);

    public async Task<OrderPlaced?> SubmitOrderAsync(OrderSubmit order, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/Order")
        {
            Content = JsonContent.Create(order, ApiJsonContext.Default.OrderSubmit)
        };
        if (!string.IsNullOrEmpty(idempotencyKey))
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }
        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        // Older APIs answer 200 without a body.
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize(body, ApiJsonContext.Default.OrderPlaced);
        }
        catch (JsonException)
        {
            // The order went through; only the undo isn't possible.
            return null;
        }
    }

    public async Task UndoOrdersAsync(IReadOnlyList<Guid> orderIds, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/Order/undo", new OrderUndo(orderIds), ApiJsonContext.Default.OrderUndo, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<MonthlySpending>> GetMonthlySpendingAsync(int months, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/Order/personal/monthly?months={months}", ApiJsonContext.Default.ListMonthlySpending, cancellationToken);

    public Task<CalendarFeed> GetCalendarFeedAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/Events/calendar/feed", ApiJsonContext.Default.CalendarFeed, cancellationToken);

    public Task<OnboardingState> GetOnboardingAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/ApplicationUser/me/onboarding", ApiJsonContext.Default.OnboardingState, cancellationToken);

    public Task DismissOnboardingAsync(CancellationToken cancellationToken = default) =>
        PostEmptyAsync("api/v1/ApplicationUser/me/onboarding/dismiss", cancellationToken);

    public Task MarkFeatureTourSeenAsync(CancellationToken cancellationToken = default) =>
        PostEmptyAsync("api/v1/ApplicationUser/me/feature-tour/seen", cancellationToken);

    public Task<UserStats> GetStatsAsync(string userId, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/ApplicationUser/{Uri.EscapeDataString(userId)}/stats", ApiJsonContext.Default.UserStats, cancellationToken);

    public async Task<IReadOnlyList<AchievementEntry>> GetAchievementEntriesAsync(string userId, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/Achievement/entries/{Uri.EscapeDataString(userId)}", ApiJsonContext.Default.ListAchievementEntry, cancellationToken);

    public async Task<IReadOnlyList<AchievementEntry>> GetUnseenAchievementsAsync(CancellationToken cancellationToken = default) =>
        await GetAsync("api/v1/Achievement/entries/unseen", ApiJsonContext.Default.ListAchievementEntry, cancellationToken);

    public async Task<GlobalSetting?> GetGlobalSettingAsync(string key, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync($"api/v1/GlobalSettings/{Uri.EscapeDataString(key)}", cancellationToken);
        // An unset setting is 204 No Content (GlobalSettingsController.GetSetting); 404 is treated the same.
        if (response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.NotFound)
        {
            return null;
        }
        await EnsureSuccessAsync(response, cancellationToken);
        if (response.Content.Headers.ContentLength == 0)
        {
            return null;
        }
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.GlobalSetting, cancellationToken);
    }

    public async Task UploadProfilePictureAsync(Base64FileUpload file, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/ApplicationUser/me/profile-picture", file, ApiJsonContext.Default.Base64FileUpload, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task DeleteProfilePictureAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync("api/v1/ApplicationUser/me/profile-picture", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task UpdateMeAsync(SelfUpdate update, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync("api/v1/ApplicationUser/me", update, ApiJsonContext.Default.SelfUpdate, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<TwoFactorStatus> GetTwoFactorStatusAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/identity/manage/2fa", new TwoFactorRequest(), ApiJsonContext.Default.TwoFactorRequest, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.TwoFactorStatus, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public Task<int> GetUnreadNotificationCountAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/Notifications/unread-count", ApiJsonContext.Default.Int32, cancellationToken);

    public async Task<IReadOnlyList<NotificationItem>> GetNotificationsAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/Notifications?unreadOnly=false&skip={skip}&take={take}", ApiJsonContext.Default.ListNotificationItem, cancellationToken);

    public Task MarkNotificationReadAsync(Guid id, CancellationToken cancellationToken = default) =>
        PostEmptyAsync($"api/v1/Notifications/{id}/read", cancellationToken);

    public Task MarkAllNotificationsReadAsync(CancellationToken cancellationToken = default) =>
        PostEmptyAsync("api/v1/Notifications/read-all", cancellationToken);

    public async Task RegisterDeviceAsync(DeviceRegistration device, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/Notifications/devices", device, ApiJsonContext.Default.DeviceRegistration, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task UnregisterDeviceAsync(string token, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/Notifications/devices/unregister", new DeviceUnregistration(token),
            ApiJsonContext.Default.DeviceUnregistration, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationPreference>> GetNotificationPreferencesAsync(CancellationToken cancellationToken = default) =>
        await GetAsync("api/v1/Notifications/preferences", ApiJsonContext.Default.ListNotificationPreference, cancellationToken);

    public async Task<IReadOnlyList<NotificationPreference>> UpdateNotificationPreferencesAsync(IReadOnlyList<NotificationPreference> preferences, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync("api/v1/Notifications/preferences", preferences.ToList(),
            ApiJsonContext.Default.ListNotificationPreference, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.ListNotificationPreference, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task<bool> CanAccessQuotesAsync(CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync("api/v1/Quote?skip=0&take=1", cancellationToken);
        return response.StatusCode != HttpStatusCode.Forbidden;
    }

    public Task<Page<OrderItem>> GetPersonalOrdersAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/Order/personal?skip={skip}&take={take}", ApiJsonContext.Default.PageOrderItem, cancellationToken);

    public async Task DeleteOrderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/Order/{id}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task RequestOrderCorrectionAsync(Guid orderId, string reason, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync($"api/v1/Order/{orderId}/correction",
            new OrderCorrectionRequest(reason), ApiJsonContext.Default.OrderCorrectionRequest, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public Task<Page<TopUpItem>> GetPersonalTopUpsAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/TopUp/personal?skip={skip}&take={take}", ApiJsonContext.Default.PageTopUpItem, cancellationToken);

    public Task<SaldoHistoryPage> GetSaldoHistoryAsync(int skip, int take, SaldoHistoryFilter filter, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/SaldoHistory?skip={skip}&take={take}&filter={FilterName(filter)}", ApiJsonContext.Default.SaldoHistoryPage, cancellationToken);

    public Task<TopUpInstructions> GetTopUpInstructionsAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/TopUp/instructions", ApiJsonContext.Default.TopUpInstructions, cancellationToken);

    private static string FilterName(SaldoHistoryFilter filter) => filter switch
    {
        SaldoHistoryFilter.Orders => "orders",
        SaldoHistoryFilter.TopUps => "topups",
        SaldoHistoryFilter.Transfers => "transfers",
        _ => "all"
    };

    public Task<Page<SaldoTransferItem>> GetSaldoTransfersAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/SaldoTransfer?skip={skip}&take={take}", ApiJsonContext.Default.PageSaldoTransferItem, cancellationToken);

    public async Task<IReadOnlyList<SaldoTransferRecipient>> GetSaldoTransferRecipientsAsync(CancellationToken cancellationToken = default) =>
        await GetAsync("api/v1/SaldoTransfer/recipients", ApiJsonContext.Default.ListSaldoTransferRecipient, cancellationToken);

    public async Task<SaldoTransferItem> SendSaldoAsync(SaldoTransferCreate transfer, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/SaldoTransfer")
        {
            Content = JsonContent.Create(transfer, ApiJsonContext.Default.SaldoTransferCreate)
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.SaldoTransferItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public Task<Page<UserSummary>> GetUsersAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/ApplicationUser?skip={skip}&take={take}", ApiJsonContext.Default.PageUserSummary, cancellationToken);

    public Task<UserSummary> GetUserProfileAsync(string userId, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/ApplicationUser/{Uri.EscapeDataString(userId)}/profile", ApiJsonContext.Default.UserSummary, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken = default) =>
        await GetAsync("api/v1/Product?all=true", ApiJsonContext.Default.ListProduct, cancellationToken);

    public async Task<IReadOnlyList<LeaderboardEntry>> GetLeaderboardAsync(Guid productId, LeaderboardPeriod period, CancellationToken cancellationToken = default)
    {
        var route = period switch
        {
            LeaderboardPeriod.Last12Hours => $"12hour/{productId}",
            LeaderboardPeriod.Month => $"monthly/{productId}",
            _ => productId.ToString()
        };
        return await GetAsync($"api/v1/Leaderboard/{route}", ApiJsonContext.Default.ListLeaderboardEntry, cancellationToken);
    }

    public async Task<UserStats> RecalculateStatsAsync(string userId, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsync($"api/v1/ApplicationUser/{Uri.EscapeDataString(userId)}/stats/recalculate", content: null, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.UserStats, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task<IReadOnlyList<AchievementListing>> GetAchievementListingAsync(string userId, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/Achievement/all-for-user/{Uri.EscapeDataString(userId)}", ApiJsonContext.Default.ListAchievementListing, cancellationToken);

    public async Task<IReadOnlyList<AchievementEntry>> GetAchievementEarnersAsync(Guid achievementId, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/Achievement/{achievementId}/earners", ApiJsonContext.Default.ListAchievementEntry, cancellationToken);

    public Task<Page<EventItem>> GetEventsAsync(int skip, int take, bool futureOnly, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/Events?skip={skip}&take={take}&futureOnly={(futureOnly ? "true" : "false")}", ApiJsonContext.Default.PageEventItem, cancellationToken);

    public Task<EventItem> GetEventAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/Events/{id}", ApiJsonContext.Default.EventItem, cancellationToken);

    public async Task RespondToEventAsync(Guid id, string status, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync($"api/v1/Events/{id}/rsvp", new EventRsvp(status), ApiJsonContext.Default.EventRsvp, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<EventItem> AnswerEventAsync(Guid id, string answer, string? note, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/v1/Events/{id}/answer", new EventAnswerSave(answer, note),
            ApiJsonContext.Default.EventAnswerSave, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.EventItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public Task<EventBringList> GetBringListAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/Events/{eventId}/bringlist", ApiJsonContext.Default.EventBringList, cancellationToken);

    public async Task<EventBringItem> AddBringItemAsync(Guid eventId, string name, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync($"api/v1/Events/{eventId}/bringlist", new EventBringItemSave(name),
            ApiJsonContext.Default.EventBringItemSave, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.EventBringItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task DeleteBringItemAsync(Guid eventId, Guid itemId, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/Events/{eventId}/bringlist/{itemId}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<EventBringItem> ClaimBringItemAsync(Guid eventId, Guid itemId, bool claim, CancellationToken cancellationToken = default)
    {
        var url = $"api/v1/Events/{eventId}/bringlist/{itemId}/claim";
        using var response = claim
            ? await httpClient.PostAsync(url, null, cancellationToken)
            : await httpClient.DeleteAsync(url, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.EventBringItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public Task<EventPhotoList> GetEventPhotosAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/Events/{eventId}/photos", ApiJsonContext.Default.EventPhotoList, cancellationToken);

    public async Task<EventPhoto> AddEventPhotoAsync(Guid eventId, Base64FileUpload photo, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync($"api/v1/Events/{eventId}/photos", photo, ApiJsonContext.Default.Base64FileUpload, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.EventPhoto, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task DeleteEventPhotoAsync(Guid eventId, Guid photoId, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/Events/{eventId}/photos/{photoId}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task DownloadEventPhotosAsync(Guid eventId, Stream destination, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync($"api/v1/Events/{eventId}/photos/archive", HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        await body.CopyToAsync(destination, cancellationToken);
    }

    public async Task UpdateEventImageAsync(Guid id, Base64FileUpload image, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync($"api/v1/Events/{id}/image", image, ApiJsonContext.Default.Base64FileUpload, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task DeleteEventAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/Events/{id}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<EventItem> CreateEventAsync(EventSave save, CancellationToken cancellationToken = default)
    {
        using var content = EventForm.Create(save);
        using var response = await httpClient.PostAsync("api/v1/Events", content, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.EventItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task UpdateEventAsync(Guid id, EventSave save, CancellationToken cancellationToken = default)
    {
        using var content = EventForm.Create(save);
        using var response = await httpClient.PutAsync($"api/v1/Events/{id}", content, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<PlaceResult>> SearchPlacesAsync(string query, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/Events/places?query={Uri.EscapeDataString(query)}", ApiJsonContext.Default.ListPlaceResult, cancellationToken);

    public Task<SearchResults> SearchAsync(string query, int take, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/search?q={Uri.EscapeDataString(query)}&take={take}", ApiJsonContext.Default.SearchResults, cancellationToken);

    public Task<TodayOverview> GetTodayAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/Today", ApiJsonContext.Default.TodayOverview, cancellationToken);

    public Task<YearInReviewStatus> GetYearInReviewStatusAsync(CancellationToken cancellationToken = default) =>
        GetAsync("api/v1/YearInReview", ApiJsonContext.Default.YearInReviewStatus, cancellationToken);

    public async Task<TopUpItem> CreateTopUpAsync(TopUpCreate topUp, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/TopUp", topUp, ApiJsonContext.Default.TopUpCreate, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.TopUpItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public Task<Page<EventPollItem>> GetEventPollsAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/EventPolls?skip={skip}&take={take}", ApiJsonContext.Default.PageEventPollItem, cancellationToken);

    public Task<EventPollItem> GetEventPollAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/EventPolls/{id}", ApiJsonContext.Default.EventPollItem, cancellationToken);

    public async Task<EventPollItem> AnswerEventPollAsync(Guid id, Guid optionId, string answer, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/v1/EventPolls/{id}/options/{optionId}/answer",
            new EventPollAnswerBody(answer), ApiJsonContext.Default.EventPollAnswerBody, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.EventPollItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task<EventPollItem> CloseEventPollAsync(Guid id, Guid optionId, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync($"api/v1/EventPolls/{id}/close",
            new EventPollCloseBody(optionId), ApiJsonContext.Default.EventPollCloseBody, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.EventPollItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task DeleteEventPollAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/EventPolls/{id}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<RoleItem>> GetRolesAsync(CancellationToken cancellationToken = default) =>
        await GetAsync("api/v1/Roles", ApiJsonContext.Default.ListRoleItem, cancellationToken);

    public Task<Page<QuoteItem>> GetQuotesAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/Quote?skip={skip}&take={take}", ApiJsonContext.Default.PageQuoteItem, cancellationToken);

    public Task<QuoteItem> GetQuoteAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync($"api/v1/Quote/{id}", ApiJsonContext.Default.QuoteItem, cancellationToken);

    public async Task<bool> ToggleQuoteVoteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsync($"api/v1/Quote/{id}/vote", content: null, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.Boolean, cancellationToken);
    }

    public async Task DeleteQuoteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/Quote/{id}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<QuoteItem> CreateQuoteAsync(QuoteCreate quote, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/Quote", quote, ApiJsonContext.Default.QuoteCreate, cancellationToken);
        return await ReadQuoteAsync(response, cancellationToken);
    }

    public async Task<QuoteItem> UpdateQuoteAsync(Guid id, QuoteSave quote, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/v1/Quote/{id}", quote, ApiJsonContext.Default.QuoteSave, cancellationToken);
        return await ReadQuoteAsync(response, cancellationToken);
    }

    private async Task<QuoteItem> ReadQuoteAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.QuoteItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task<ProductWishList> GetProductWishesAsync(string status, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/ProductWish?status={Uri.EscapeDataString(status)}", ApiJsonContext.Default.ProductWishList, cancellationToken);

    public async Task<ProductWishItem> CreateProductWishAsync(ProductWishCreate wish, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/ProductWish", wish, ApiJsonContext.Default.ProductWishCreate, cancellationToken);
        return await ReadProductWishAsync(response, cancellationToken);
    }

    public async Task<ProductWishItem> ToggleProductWishVoteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsync($"api/v1/ProductWish/{id}/vote", content: null, cancellationToken);
        return await ReadProductWishAsync(response, cancellationToken);
    }

    public async Task DeleteProductWishAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/ProductWish/{id}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<ProductWishItem> SetProductWishStatusAsync(Guid id, string status, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PutAsJsonAsync($"api/v1/ProductWish/{id}/status",
            new ProductWishStatusUpdate { Status = status }, ApiJsonContext.Default.ProductWishStatusUpdate, cancellationToken);
        return await ReadProductWishAsync(response, cancellationToken);
    }

    private async Task<ProductWishItem> ReadProductWishAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(ApiJsonContext.Default.ProductWishItem, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    public async Task<IReadOnlyList<Reaction>> GetReactionsAsync(Guid targetId, string targetType, CancellationToken cancellationToken = default) =>
        await GetAsync($"api/v1/Reactions/{targetId}/{Uri.EscapeDataString(targetType)}", ApiJsonContext.Default.ListReaction, cancellationToken);

    public async Task ToggleReactionAsync(ToggleReaction reaction, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("api/v1/Reactions/toggle", reaction, ApiJsonContext.Default.ToggleReaction, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task DeleteReactionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.DeleteAsync($"api/v1/Reactions/{id}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task PostEmptyAsync(string url, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsync(url, content: null, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<T> GetAsync<T>(string url, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(url, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken)
               ?? throw new ApiException(response.StatusCode, "Empty response");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = response.ReasonPhrase ?? response.StatusCode.ToString();
        string? code = null;
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var doc = JsonDocument.Parse(body);
                // The detail is written for the user (e.g. "Onvoldoende saldo ..."); the title is generic.
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("detail", out var detail) &&
                    detail.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(detail.GetString()))
                {
                    message = detail.GetString()!;
                }
                else if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("title", out var title) &&
                    title.ValueKind == JsonValueKind.String)
                {
                    message = title.GetString() ?? message;
                }
                // What the client can act on, e.g. minimum_saldo.
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("code", out var codeElement) &&
                    codeElement.ValueKind == JsonValueKind.String)
                {
                    code = codeElement.GetString();
                }
            }
        }
        catch (JsonException)
        {
            // Not ProblemDetails; keep the reason phrase.
        }

        throw new ApiException(response.StatusCode, message, code);
    }
}
