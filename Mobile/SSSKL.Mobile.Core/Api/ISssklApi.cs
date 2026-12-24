
using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Core.Api;

/// <summary>The part of the SSSKL API (<c>/api/v1</c>) that the native screens use.</summary>
public interface ISssklApi
{
    Task<CurrentUser> GetMeAsync(CancellationToken cancellationToken = default);
    Task<OrderInitialize> GetOrderInitializeAsync(CancellationToken cancellationToken = default);
    /// <summary>Places the order; returns what can be undone, or null from an API that doesn't say (older versions).</summary>
    /// <param name="idempotencyKey">Sent as Idempotency-Key: the same key again returns the first result instead of charging twice.</param>
    Task<OrderPlaced?> SubmitOrderAsync(OrderSubmit order, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <summary>Undoes orders you just placed (see <see cref="OrderPlaced.UndoUntil"/>); the saldo is refunded.</summary>
    Task UndoOrdersAsync(IReadOnlyList<Guid> orderIds, CancellationToken cancellationToken = default);

    /// <summary>What you spent per month over the last <paramref name="months"/> months, oldest first.</summary>
    Task<IReadOnlyList<MonthlySpending>> GetMonthlySpendingAsync(int months, CancellationToken cancellationToken = default);

    /// <summary>Your personal calendar feed (created on first use).</summary>
    Task<CalendarFeed> GetCalendarFeedAsync(CancellationToken cancellationToken = default);
    /// <summary>The onboarding checklist (passkey, push, picture, calendar feed); older APIs answer 404.</summary>
    Task<OnboardingState> GetOnboardingAsync(CancellationToken cancellationToken = default);

    /// <summary>Closes the onboarding checklist on every device.</summary>
    Task DismissOnboardingAsync(CancellationToken cancellationToken = default);

    /// <summary>"Ontdek SSSKL" was seen: it no longer opens by itself, on the website or in the app.</summary>
    Task MarkFeatureTourSeenAsync(CancellationToken cancellationToken = default);

    Task<UserStats> GetStatsAsync(string userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AchievementEntry>> GetAchievementEntriesAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Returns the unseen achievement entries. The server marks them seen in the same call.</summary>
    Task<IReadOnlyList<AchievementEntry>> GetUnseenAchievementsAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns null when the setting doesn't exist.</summary>
    Task<GlobalSetting?> GetGlobalSettingAsync(string key, CancellationToken cancellationToken = default);

    Task UploadProfilePictureAsync(Base64FileUpload file, CancellationToken cancellationToken = default);
    Task DeleteProfilePictureAsync(CancellationToken cancellationToken = default);

    /// <summary>Changes the signed-in user's name and phone number; null fields stay as they are.</summary>
    Task UpdateMeAsync(SelfUpdate update, CancellationToken cancellationToken = default);

    Task<TwoFactorStatus> GetTwoFactorStatusAsync(CancellationToken cancellationToken = default);

    Task<int> GetUnreadNotificationCountAsync(CancellationToken cancellationToken = default);

    /// <summary>Read and unread notifications, newest first.</summary>
    Task<IReadOnlyList<NotificationItem>> GetNotificationsAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task MarkNotificationReadAsync(Guid id, CancellationToken cancellationToken = default);
    Task MarkAllNotificationsReadAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores this device's push token for the signed-in user (it moves from whoever had it before).</summary>
    Task RegisterDeviceAsync(DeviceRegistration device, CancellationToken cancellationToken = default);

    /// <summary>Stops pushes to this device for the signed-in user.</summary>
    Task UnregisterDeviceAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>The notification types the user can turn push off for, with their choice.</summary>
    Task<IReadOnlyList<NotificationPreference>> GetNotificationPreferencesAsync(CancellationToken cancellationToken = default);

    /// <summary>Changes the given types; returns all preferences.</summary>
    Task<IReadOnlyList<NotificationPreference>> UpdateNotificationPreferencesAsync(IReadOnlyList<NotificationPreference> preferences, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the user may see quotes (they are limited to some roles), probed like the SPA menu does:
    /// only a 403 hides them.
    /// </summary>
    Task<bool> CanAccessQuotesAsync(CancellationToken cancellationToken = default);

    Task<Page<OrderItem>> GetPersonalOrdersAsync(int skip, int take, CancellationToken cancellationToken = default);

    /// <summary>Deletes one of your own orders (admins: any order); the saldo is refunded.</summary>
    Task DeleteOrderAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Asks an admin to take back one of your orders that you can no longer delete yourself.</summary>
    Task RequestOrderCorrectionAsync(Guid orderId, string reason, CancellationToken cancellationToken = default);

    Task<Page<TopUpItem>> GetPersonalTopUpsAsync(int skip, int take, CancellationToken cancellationToken = default);

    /// <summary>Everything that changed your saldo (orders, top-ups and charges, transfers), newest first.</summary>
    Task<SaldoHistoryPage> GetSaldoHistoryAsync(int skip, int take, SaldoHistoryFilter filter, CancellationToken cancellationToken = default);

    /// <summary>GET api/v1/TopUp/instructions: how to top up ("Zo waardeer je op").</summary>
    Task<TopUpInstructions> GetTopUpInstructionsAsync(CancellationToken cancellationToken = default);

    /// <summary>The saldo transfers you sent or received, newest first.</summary>
    Task<Page<SaldoTransferItem>> GetSaldoTransfersAsync(int skip, int take, CancellationToken cancellationToken = default);

    /// <summary>The members you can send saldo to, by name.</summary>
    Task<IReadOnlyList<SaldoTransferRecipient>> GetSaldoTransferRecipientsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends saldo; 409 (<see cref="ApiException"/>) when your saldo isn't enough.
    /// <paramref name="idempotencyKey"/> is sent as Idempotency-Key: the same key again returns the first transfer.
    /// </summary>
    Task<SaldoTransferItem> SendSaldoAsync(SaldoTransferCreate transfer, string idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary>All members with their saldo (the saldo list).</summary>
    Task<Page<UserSummary>> GetUsersAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<UserSummary> GetUserProfileAsync(string userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Product>> GetProductsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LeaderboardEntry>> GetLeaderboardAsync(Guid productId, LeaderboardPeriod period, CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalculates a user's statistics. Users may do this once every seven days: a 429 <see cref="ApiException"/> otherwise.
    /// </summary>
    Task<UserStats> RecalculateStatsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Every achievement with the user's progress.</summary>
    Task<IReadOnlyList<AchievementListing>> GetAchievementListingAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>A page of events.</summary>
    /// <param name="futureOnly">Only events that haven't ended yet.</param>
    Task<Page<EventItem>> GetEventsAsync(int skip, int take, bool futureOnly, CancellationToken cancellationToken = default);
    Task<EventItem> GetEventAsync(Guid id, CancellationToken cancellationToken = default);
    Task RespondToEventAsync(Guid id, string status, CancellationToken cancellationToken = default);
    /// <summary>Ja, Misschien or Nee (<see cref="EventAnswer"/>) with a note; returns the event as the user sees it.</summary>
    Task<EventItem> AnswerEventAsync(Guid id, string answer, string? note, CancellationToken cancellationToken = default);
    Task<EventBringList> GetBringListAsync(Guid eventId, CancellationToken cancellationToken = default);
    Task<EventBringItem> AddBringItemAsync(Guid eventId, string name, CancellationToken cancellationToken = default);
    Task DeleteBringItemAsync(Guid eventId, Guid itemId, CancellationToken cancellationToken = default);
    /// <summary>Claims ("ik neem het mee") or frees an item; 409 when someone else claimed it first.</summary>
    Task<EventBringItem> ClaimBringItemAsync(Guid eventId, Guid itemId, bool claim, CancellationToken cancellationToken = default);
    Task<EventPhotoList> GetEventPhotosAsync(Guid eventId, CancellationToken cancellationToken = default);
    /// <summary>The API re-encodes the photo; 409 at the event's maximum.</summary>
    Task<EventPhoto> AddEventPhotoAsync(Guid eventId, Base64FileUpload photo, CancellationToken cancellationToken = default);
    Task DeleteEventPhotoAsync(Guid eventId, Guid photoId, CancellationToken cancellationToken = default);
    /// <summary>Every photo of the event as one zip, copied into <paramref name="destination"/> (404 without photos).</summary>
    Task DownloadEventPhotosAsync(Guid eventId, Stream destination, CancellationToken cancellationToken = default);
    Task UpdateEventImageAsync(Guid id, Base64FileUpload image, CancellationToken cancellationToken = default);
    Task DeleteEventAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Creates an event (members and admins) and returns it.</summary>
    Task<EventItem> CreateEventAsync(EventSave save, CancellationToken cancellationToken = default);
    /// <summary>Changes an event (its organisers and admins).</summary>
    Task UpdateEventAsync(Guid id, EventSave save, CancellationToken cancellationToken = default);
    /// <summary>The event form's location search; empty below 3 characters or without a search key on the server.</summary>
    Task<IReadOnlyList<PlaceResult>> SearchPlacesAsync(string query, CancellationToken cancellationToken = default);
    /// <summary>
    /// The site search (the Meer tab's search bar): members, events, quotes and products the user may see,
    /// at most <paramref name="take"/> per group; empty groups below 2 characters.
    /// </summary>
    Task<SearchResults> SearchAsync(string query, int take, CancellationToken cancellationToken = default);
    /// <summary>Kassa's "Vandaag" strip: today's events and the polls you haven't answered (members and admins).</summary>
    Task<TodayOverview> GetTodayAsync(CancellationToken cancellationToken = default);
    /// <summary>Admins: tops up a member's saldo and returns the booked top-up.</summary>
    Task<TopUpItem> CreateTopUpAsync(TopUpCreate topUp, CancellationToken cancellationToken = default);
    /// <summary>Whether the Jaaroverzicht can be opened now, and for which year (members and admins).</summary>
    Task<YearInReviewStatus> GetYearInReviewStatusAsync(CancellationToken cancellationToken = default);
    /// <summary>The date polls you may answer: open ones first.</summary>
    Task<Page<EventPollItem>> GetEventPollsAsync(int skip, int take, CancellationToken cancellationToken = default);
    Task<EventPollItem> GetEventPollAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Sets your <see cref="EventPollAnswer"/> for one option; returns the poll as it is now.</summary>
    Task<EventPollItem> AnswerEventPollAsync(Guid id, Guid optionId, string answer, CancellationToken cancellationToken = default);
    /// <summary>Closes the poll on the picked option (its creator or an admin).</summary>
    Task<EventPollItem> CloseEventPollAsync(Guid id, Guid optionId, CancellationToken cancellationToken = default);
    Task DeleteEventPollAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>The roles an event can be limited to (without the protected ones).</summary>
    Task<IReadOnlyList<RoleItem>> GetRolesAsync(CancellationToken cancellationToken = default);

    Task<Page<QuoteItem>> GetQuotesAsync(int skip, int take, CancellationToken cancellationToken = default);
    Task<QuoteItem> GetQuoteAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Votes, or takes your vote back. Returns whether you voted now.</summary>
    Task<bool> ToggleQuoteVoteAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteQuoteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<QuoteItem> CreateQuoteAsync(QuoteCreate quote, CancellationToken cancellationToken = default);
    Task<QuoteItem> UpdateQuoteAsync(Guid id, QuoteSave quote, CancellationToken cancellationToken = default);

    /// <summary>Product wishes with this status (open, added, declined), most votes first.</summary>
    Task<ProductWishList> GetProductWishesAsync(string status, CancellationToken cancellationToken = default);
    /// <summary>Adds a wish; 409 when the same wish is already open or you have too many open wishes.</summary>
    Task<ProductWishItem> CreateProductWishAsync(ProductWishCreate wish, CancellationToken cancellationToken = default);
    /// <summary>Adds or removes your vote and returns the wish.</summary>
    Task<ProductWishItem> ToggleProductWishVoteAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteProductWishAsync(Guid id, CancellationToken cancellationToken = default);
    /// <summary>Admins: marks a wish as added, declined or open again.</summary>
    Task<ProductWishItem> SetProductWishStatusAsync(Guid id, string status, CancellationToken cancellationToken = default);

    /// <summary>Comments on an event, quote or reaction, each with its replies and likes.</summary>
    Task<IReadOnlyList<Reaction>> GetReactionsAsync(Guid targetId, string targetType, CancellationToken cancellationToken = default);
    Task ToggleReactionAsync(ToggleReaction reaction, CancellationToken cancellationToken = default);
    /// <summary>Deletes your own reaction (admins: any), with its replies.</summary>
    Task DeleteReactionAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Everyone who earned an achievement, with their name and picture.</summary>
    Task<IReadOnlyList<AchievementEntry>> GetAchievementEarnersAsync(Guid achievementId, CancellationToken cancellationToken = default);
}
