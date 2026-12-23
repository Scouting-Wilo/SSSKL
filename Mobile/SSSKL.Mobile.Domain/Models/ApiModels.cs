namespace SSSKL.Mobile.Domain.Models;

// Client-side copies of the API DTOs (SSSKL.Contracts), limited to the fields the app uses.
// SSSKL.Contracts isn't referenced because it pulls in Domain, Identity.Stores and Mediator.

public sealed record CurrentUser
{
    public string Id { get; init; } = "";
    public string UserName { get; init; } = "";
    public string FullName { get; init; } = "";
    public string? Name { get; init; }
    public string? Surname { get; init; }
    public string? Email { get; init; }
    public bool EmailConfirmed { get; init; }
    public string? PhoneNumber { get; init; }
    public decimal Saldo { get; init; }
    public string? ProfilePictureUrl { get; init; }
    public string? Description { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = [];
    /// <summary>An admin without 2FA or a passkey: admin pages refuse them (older APIs leave it out: false).</summary>
    public bool SecondFactorRequired { get; init; }
    /// <summary>A self-registered account an admin hasn't approved yet: the API refuses it member data (older APIs: false).</summary>
    public bool MembershipPending { get; init; }
    /// <summary>A review account (Reviewer role only): it can look around but not order or change anything.</summary>
    public bool ReadOnly { get; init; }
    /// <summary>
    /// "Ontdek SSSKL" wasn't seen since it was last reset: the app opens it once by itself (older APIs leave it
    /// out: false, so it never opens by itself).
    /// </summary>
    public bool FeatureTourPending { get; init; }
    /// <summary>
    /// The features admins switched off (<see cref="AppFeatures"/>): their pages and entries disappear. Older APIs
    /// leave it out: everything on.
    /// </summary>
    public IReadOnlyList<string>? DisabledFeatures { get; init; }

    public string DisplayName => string.IsNullOrWhiteSpace(FullName) ? UserName : FullName;
    public bool IsInRole(string role) => Roles.Contains(role, StringComparer.Ordinal);

    /// <summary>False when admins switched <paramref name="feature"/> (an <see cref="AppFeatures"/> name) off.</summary>
    public bool IsFeatureEnabled(string feature) =>
        DisabledFeatures?.Contains(feature, StringComparer.OrdinalIgnoreCase) != true;
}

public sealed record OrderInitialize
{
    public IReadOnlyList<OrderProduct> Products { get; init; } = [];
    public IReadOnlyList<OrderUser> Users { get; init; } = [];
    /// <summary>Your most ordered products, most ordered first; empty from older APIs.</summary>
    public IReadOnlyList<Guid> FrequentProductIds { get; init; } = [];
    /// <summary>The product categories in Kassa order (lowest <see cref="ProductCategory.SortOrder"/> first); empty from older APIs.</summary>
    public IReadOnlyList<ProductCategory> Categories { get; init; } = [];
}

/// <summary>A product on sale in the Kassa.</summary>
/// <param name="TrackStock">False: the stock isn't tracked (older APIs leave it out: tracked).</param>
/// <param name="CategoryId">The Kassa group (one of <see cref="OrderInitialize.Categories"/>); null: no category.</param>
/// <param name="ImageUrl">The picture (a square JPEG, relative to the API); null: none.</param>
/// <param name="IsLowStock">The stock is tracked and at or below the low-stock setting (older APIs leave it out: false).</param>
public sealed record OrderProduct(
    Guid Id, string Name, int Stock, decimal Price, bool TrackStock = true,
    Guid? CategoryId = null, string? CategoryName = null, string? ImageUrl = null, bool IsLowStock = false);

/// <summary>A group of products in the Kassa (ProductCategoryDto).</summary>
public sealed record ProductCategory(Guid Id, string Name, int SortOrder);

/// <summary>The answer to <c>POST order</c> (OrderPlacedDto); older APIs send no body.</summary>
public sealed record OrderPlaced
{
    public IReadOnlyList<Guid> OrderIds { get; init; } = [];
    /// <summary>UTC; after this the orders can't be undone by whoever placed them.</summary>
    public DateTime UndoUntil { get; init; }
}

/// <summary>The body of <c>POST order/undo</c>.</summary>
public sealed record OrderUndo(IReadOnlyList<Guid> OrderIds);

/// <summary>What you spent in one calendar month (MonthlySpendingDto).</summary>
public sealed record MonthlySpending
{
    public int Year { get; init; }
    /// <summary>1 to 12.</summary>
    public int Month { get; init; }
    public decimal Total { get; init; }
    public int Amount { get; init; }
    public IReadOnlyList<ProductSpending> Products { get; init; } = [];
}

public sealed record ProductSpending(string ProductName, int Amount, decimal Total);

/// <summary>Your personal calendar feed (CalendarFeedDto).</summary>
public sealed record CalendarFeed(string Path);

/// <summary>
/// <c>GET applicationuser/me/onboarding</c>: the onboarding checklist's steps on the server's side, and whether the
/// member closed it (on any device).
/// </summary>
public sealed record OnboardingState(bool HasPasskey, bool HasPush, bool HasProfilePicture, bool HasCalendarFeed, bool Dismissed);

public sealed record OrderUser(string Id, string FullName, string? ProfilePictureUrl);

/// <summary><c>POST order</c> (OrderSubmitDto): the products, who they are for, and how many of each.</summary>
/// <param name="ProductAmounts">Optional: a different amount per product (product id → amount); the others use
/// <paramref name="Amount"/>. Only sent when the amounts differ.</param>
public sealed record OrderSubmit(
    IReadOnlyList<Guid> Products, IReadOnlyList<Guid> Users, int Amount, bool Split,
    IReadOnlyDictionary<Guid, int>? ProductAmounts = null);

/// <summary><c>GET applicationuser/{id}/stats</c> (UserStatDto). Only for yourself, or any user for admins.</summary>
public sealed record UserStats
{
    /// <summary>The API's "no data" value for the minimum-minutes records (int.MaxValue).</summary>
    public const int NoMinutes = int.MaxValue;

    public string UserId { get; init; } = "";
    public int TotalOrders { get; init; }
    public int TotalItemsBought { get; init; }
    public decimal TotalSpent { get; init; }
    public decimal TotalTopUp { get; init; }
    public int QuoteCount { get; init; }
    public int QuoteVotesGiven { get; init; }
    public int QuoteVotesReceived { get; init; }
    public int ReactionCount { get; init; }
    public int CurrentStreak { get; init; }
    public DateTime? LastActivityDate { get; init; }
    public DateTime? MembershipStartDate { get; init; }
    public int MaxOrdersPerHour { get; init; }
    public int MinMinutesBetweenOrders { get; init; }
    public int MinMinutesBetweenTopUp { get; init; }
    public decimal MaxSingleTopUp { get; init; }
    public DateTime? LastOrderDate { get; init; }
    public DateTime? LastTopUpDate { get; init; }
    public DateTime? LastStatsRecalculatedAt { get; init; }
}

public sealed record AchievementEntry
{
    public Guid Id { get; init; }
    public Guid AchievementId { get; init; }
    public string AchievementName { get; init; } = "";
    public string AchievementDescription { get; init; } = "";
    public DateTime DateAdded { get; init; }
    public string? ImageUrl { get; init; }
    public string Tier { get; init; } = "";
    public Guid? ParentAchievementId { get; init; }
    public string? ParentAchievementName { get; init; }
    // Set on the earners list (achievement/{id}/earners).
    public string? UserId { get; init; }
    public string? UserName { get; init; }
    public string? UserFullName { get; init; }
    public string? UserProfilePictureUrl { get; init; }
}

/// <summary>An achievement with one user's progress (<c>achievement/all-for-user/{userId}</c>).</summary>
public sealed record AchievementListing
{
    public Guid Id { get; init; }
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public DateTime? DateAdded { get; init; }
    public string? ImageUrl { get; init; }
    public bool Completed { get; init; }
    public string Tier { get; init; } = "";
    public Guid? ParentAchievementId { get; init; }
    public string? ParentAchievementName { get; init; }
}

/// <summary>A page of a list (PaginationObject).</summary>
public sealed record Page<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalCount { get; init; }
}

/// <summary>One of your orders (OrderDto). <see cref="CreatedOn"/> is UTC.</summary>
public sealed record OrderItem
{
    public Guid Id { get; init; }
    public DateTime CreatedOn { get; init; }
    public string ProductName { get; init; } = "";
    public int Amount { get; init; }
    public decimal Paid { get; init; }
    /// <summary>Whether you can still delete it yourself; null from older APIs (then you always could).</summary>
    public bool? CanDelete { get; init; }
    /// <summary>The latest correction request: "Pending", "Rejected" or null.</summary>
    public string? CorrectionStatus { get; init; }
}

/// <summary>The body of <c>POST v1/order/{id}/correction</c>.</summary>
public sealed record OrderCorrectionRequest(string Reason);

/// <summary>One of your top-ups (TopUpDto). <see cref="CreatedOn"/> is UTC.</summary>
/// <summary>Which changes GET api/v1/saldohistory lists.</summary>
public enum SaldoHistoryFilter
{
    All,
    Orders,
    TopUps,
    Transfers
}

/// <summary>One change of your saldo (SaldoHistoryEntryDto). <see cref="CreatedOn"/> is UTC.</summary>
public sealed record SaldoHistoryEntry
{
    public Guid Id { get; init; }
    /// <summary>order, topUp, charge, transferIn, transferOut or refund; a newer API may add kinds.</summary>
    public string Kind { get; init; } = "";
    public DateTime CreatedOn { get; init; }
    /// <summary>Signed: negative took money off the saldo.</summary>
    public decimal Amount { get; init; }
    public string? ProductName { get; init; }
    public int? Quantity { get; init; }
    public string? Description { get; init; }
    public string? OtherUserId { get; init; }
    public string? OtherUserName { get; init; }
    /// <summary>The saldo right after this change; null on a filtered list.</summary>
    public decimal? BalanceAfter { get; init; }
    /// <summary>Orders: an approved correction took it back (a refund line follows). The id is then the correction's.</summary>
    public bool? Refunded { get; init; }
    /// <summary>Orders: you can still delete it yourself. Null from an older API.</summary>
    public bool? CanDelete { get; init; }
    /// <summary>Orders: Pending, Approved or Rejected when a correction was asked for.</summary>
    public string? CorrectionStatus { get; init; }
}

/// <summary>"Zo waardeer je op" (GET api/v1/TopUp/instructions), set by admins.</summary>
public sealed record TopUpInstructions
{
    public bool Configured { get; init; }
    public string? Text { get; init; }
    public string? Iban { get; init; }
    public string? AccountName { get; init; }
    /// <summary>An https link only.</summary>
    public string? PaymentLink { get; init; }
}

/// <summary>A page of the saldo history and the saldo now.</summary>
public sealed record SaldoHistoryPage
{
    public IReadOnlyList<SaldoHistoryEntry> Items { get; init; } = [];
    public int TotalCount { get; init; }
    public decimal CurrentSaldo { get; init; }
}

public sealed record TopUpItem
{
    public Guid Id { get; init; }
    public decimal Saldo { get; init; }
    public DateTime CreatedOn { get; init; }
    /// <summary>Why the saldo changed (e.g. "Contributie 2027" for a charge, a negative saldo); null for plain top-ups and older APIs.</summary>
    public string? Description { get; init; }
}

/// <summary>A member as other members see them (ApplicationUserDto): saldo list and profiles.</summary>
public sealed record UserSummary
{
    public string Id { get; init; } = "";
    public string UserName { get; init; } = "";
    public string FullName { get; init; } = "";
    public decimal Saldo { get; init; }
    public string? ProfilePictureUrl { get; init; }
    public string? Description { get; init; }

    public string DisplayName => string.IsNullOrWhiteSpace(FullName) ? UserName : FullName;
}

/// <summary>A product (ProductDto), for the leaderboard's product choice.</summary>
public sealed record Product
{
    public Guid Id { get; init; }
    public string Name { get; init; } = "";
    public bool EnableLeaderboard { get; init; }
}

/// <summary>An event (EventDto). Times are UTC.</summary>
public sealed record EventItem
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";
    /// <summary>HTML from the SPA's editor.</summary>
    public string Description { get; init; } = "";
    public string? ImageUrl { get; init; }
    public DateTime StartDateTime { get; init; }
    public DateTime EndDateTime { get; init; }
    public string CreatorName { get; init; } = "";
    public string CreatorId { get; init; } = "";
    public string? CreatorProfilePictureUrl { get; init; }
    /// <summary>The creator first, then the co-organisers. Empty from APIs older than organisers.</summary>
    public IReadOnlyList<EventMember> Organisers { get; init; } = [];
    public IReadOnlyList<EventMember> AcceptedUsers { get; init; } = [];
    public IReadOnlyList<EventMember> DeclinedUsers { get; init; } = [];
    /// <summary>"Misschien" (empty from older APIs).</summary>
    public IReadOnlyList<EventMember> MaybeUsers { get; init; } = [];
    /// <summary><see cref="EventResponse.Accepted"/>, <see cref="EventResponse.Declined"/> or null.</summary>
    public string? UserResponse { get; init; }
    /// <summary><see cref="EventAnswer.Yes"/>, <see cref="EventAnswer.Maybe"/>, <see cref="EventAnswer.No"/> or null (also from older APIs).</summary>
    public string? UserAnswer { get; init; }
    public string? UserNote { get; init; }
    public string? LocationName { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public IReadOnlyList<string> RequiredRoles { get; init; } = [];
    /// <summary>UTC; after it nobody can respond. Null: no deadline (and from older APIs).</summary>
    public DateTime? ResponseDeadline { get; init; }
    /// <summary>The most people that can attend; null: no limit.</summary>
    public int? MaxAttendees { get; init; }
    public bool ResponsesClosed { get; init; }
    public bool IsFull { get; init; }
    /// <summary>Only in the answer to a create: how many events it made (more than 1 for a repeating event).</summary>
    public int? CreatedCount { get; init; }
}

public sealed record EventMember(string UserId, string UserName, string? ProfilePictureUrl)
{
    /// <summary>The note they gave with their answer; null: none.</summary>
    public string? Note { get; init; }
}

/// <summary>The answers of PUT events/{id}/answer ("Misschien" is not in v1's EventResponseStatus).</summary>
public static class EventAnswer
{
    public const string Yes = "yes";
    public const string Maybe = "maybe";
    public const string No = "no";
}

public sealed record EventAnswerSave(string Answer, string? Note);

/// <summary>Something on an event's "wie neemt wat mee" list (EventBringItemDto).</summary>
public sealed record EventBringItem
{
    public Guid Id { get; init; }
    public string Name { get; init; } = "";
    /// <summary>Who brings it; null: still open.</summary>
    public EventMember? ClaimedBy { get; init; }
}

public sealed record EventBringList
{
    public IReadOnlyList<EventBringItem> Items { get; init; } = [];
    /// <summary>Organisers and admins add and remove items.</summary>
    public bool CanManage { get; init; }
}

public sealed record EventBringItemSave(string Name);

/// <summary>A photo a member added to an event (EventPhotoDto); the URLs are relative to the API.</summary>
public sealed record EventPhoto
{
    public Guid Id { get; init; }
    public string ImageUrl { get; init; } = "";
    public string ThumbnailUrl { get; init; } = "";
    public string? UploadedById { get; init; }
    public string UploadedByName { get; init; } = "";
    public DateTime CreatedOn { get; init; }
    /// <summary>The uploader, the organiser and admins remove a photo.</summary>
    public bool CanDelete { get; init; }
}

public sealed record EventPhotoList
{
    public IReadOnlyList<EventPhoto> Items { get; init; } = [];
    /// <summary>Members and admins who may see the event add photos.</summary>
    public bool CanUpload { get; init; }
    public int MaxPhotos { get; init; }
}

/// <summary>A new or changed event, as the event form sends it (EventCreateDto, multipart form). Times are UTC.</summary>
public sealed record EventSave
{
    public string Title { get; init; } = "";
    /// <summary>HTML, like the SPA's editor writes.</summary>
    public string Description { get; init; } = "";
    public DateTime StartDateTime { get; init; }
    public DateTime EndDateTime { get; init; }
    public DateTime? ResponseDeadline { get; init; }
    public int? MaxAttendees { get; init; }
    public string? LocationName { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public IReadOnlyList<string> RequiredRoles { get; init; } = [];
    /// <summary>Every organiser, the creator included (the API keeps the organisers when the list is left out).</summary>
    public IReadOnlyList<string> OrganiserIds { get; init; } = [];
    /// <summary>The closed date poll the event is planned from (create only); the API links the poll to the event.</summary>
    public Guid? PollId { get; init; }
    /// <summary>Create only: "weekly", "biweekly" or "monthly" makes the event again on every date until <see cref="RepeatUntil"/>.</summary>
    public string? Repeat { get; init; }
    /// <summary>The last day a repeat may fall on (a plain date, read in club time).</summary>
    public DateOnly? RepeatUntil { get; init; }
}

/// <summary>A place from the event form's location search (PlaceDto).</summary>
public sealed record PlaceResult(string Name, string? Address, double Latitude, double Longitude);

/// <summary>A role (RoleDto), e.g. to limit who may come to an event.</summary>
public sealed record RoleItem(string Id, string Name);

/// <summary>The API's EventResponseStatus values (sent as strings).</summary>
public static class EventResponse
{
    public const string Accepted = "Accepted";
    public const string Declined = "Declined";
}

public sealed record EventRsvp(string Status);

/// <summary>A date poll for planning an event (EventPollDto). Times are UTC.</summary>
public sealed record EventPollItem
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";
    /// <summary>Plain text.</summary>
    public string Description { get; init; } = "";
    public string CreatorId { get; init; } = "";
    public string CreatorName { get; init; } = "";
    public string? CreatorProfilePictureUrl { get; init; }
    public DateTime CreatedOn { get; init; }
    public DateTime? Deadline { get; init; }
    public IReadOnlyList<string> RequiredRoles { get; init; } = [];
    public bool IsClosed { get; init; }
    public DateTime? ClosedOn { get; init; }
    /// <summary>Closed or past the deadline: answers can't be changed.</summary>
    public bool VotingClosed { get; init; }
    public Guid? ChosenOptionId { get; init; }
    /// <summary>The event planned from the poll.</summary>
    public Guid? EventId { get; init; }
    /// <summary>You may edit, close and delete it (the creator or an admin).</summary>
    public bool CanManage { get; init; }
    public bool HasAnswered { get; init; }
    public int RespondentCount { get; init; }
    /// <summary>By start.</summary>
    public IReadOnlyList<EventPollOptionItem> Options { get; init; } = [];
}

/// <summary>A date option of a poll, with the answers (EventPollOptionDto).</summary>
public sealed record EventPollOptionItem
{
    public Guid Id { get; init; }
    public DateTime StartDateTime { get; init; }
    public DateTime? EndDateTime { get; init; }
    public int YesCount { get; init; }
    public int MaybeCount { get; init; }
    public int NoCount { get; init; }
    public IReadOnlyList<EventMember> YesUsers { get; init; } = [];
    public IReadOnlyList<EventMember> MaybeUsers { get; init; } = [];
    public IReadOnlyList<EventMember> NoUsers { get; init; } = [];
    /// <summary>Your answer (<see cref="EventPollAnswer"/>), or null.</summary>
    public string? UserAnswer { get; init; }
}

/// <summary>The API's EventPollAnswer values (sent as strings): Ja, Misschien, Nee.</summary>
public static class EventPollAnswer
{
    public const string Yes = "Yes";
    public const string Maybe = "Maybe";
    public const string No = "No";
}

public sealed record EventPollAnswerBody(string Answer);

public sealed record EventPollCloseBody(Guid OptionId);

/// <summary>A quote (QuoteDto).</summary>
public sealed record QuoteItem
{
    public Guid Id { get; init; }
    public string Text { get; init; } = "";
    public DateTime DateSaid { get; init; }
    public UserSummary? CreatedBy { get; init; }
    public IReadOnlyList<QuoteAuthor> Authors { get; init; } = [];
    public int VoteCount { get; init; }
    public int CommentsCount { get; init; }
    public bool HasVoted { get; init; }
    /// <summary>The roles that may see it; empty: everyone who may see quotes.</summary>
    public IReadOnlyList<string> VisibleToRoles { get; init; } = [];
}

/// <summary>A quote as the form saves it (PUT api/v1/quote/{id}, QuoteUpdateDto).</summary>
public record QuoteSave
{
    public string Text { get; init; } = "";
    public DateTime DateSaid { get; init; }
    public IReadOnlyList<QuoteAuthorSave> Authors { get; init; } = [];
    public IReadOnlyList<string> VisibleToRoles { get; init; } = [];
}

/// <summary>A new quote (POST api/v1/quote, QuoteCreateDto): also whether to notify everyone who may see it.</summary>
public sealed record QuoteCreate : QuoteSave
{
    public bool SendNotification { get; init; }
}

/// <summary>Who said it: a member's id, or a free-text name.</summary>
public sealed record QuoteAuthorSave
{
    public string? ApplicationUserId { get; init; }
    public string? CustomName { get; init; }
}

/// <summary>Who said it: a member (<see cref="ApplicationUser"/>) or a free-text name.</summary>
public sealed record QuoteAuthor
{
    public Guid Id { get; init; }
    public string? ApplicationUserId { get; init; }
    public UserSummary? ApplicationUser { get; init; }
    public string? CustomName { get; init; }

    public string DisplayName => ApplicationUser?.DisplayName ?? CustomName ?? "";
}

/// <summary>
/// A comment or reaction (ReactionDto) on an event, quote or another reaction. Children with 👍 or ❤️ are
/// likes; other children are replies.
/// </summary>
public sealed record Reaction
{
    public Guid Id { get; init; }
    public string UserId { get; init; } = "";
    public string UserName { get; init; } = "";
    public string? ProfilePictureUrl { get; init; }
    public string Content { get; init; } = "";
    public string? TargetUserName { get; init; }
    public DateTime CreatedOn { get; init; }
    public IReadOnlyList<Reaction> Reactions { get; init; } = [];
}

/// <summary>What a reaction is on (ReactionTargetType).</summary>
public static class ReactionTarget
{
    public const string Event = "Event";
    public const string Quote = "Quote";
    public const string Reaction = "Reaction";
}

/// <summary>Adds the reaction, or removes it when you already placed the same one (<c>reactions/toggle</c>).</summary>
public sealed record ToggleReaction(Guid TargetId, string TargetType, string Content);

public enum LeaderboardPeriod
{
    Last12Hours,
    Month,
    AllTime
}

public sealed record LeaderboardEntry
{
    public int Position { get; init; }
    public string FullName { get; init; } = "";
    public int Amount { get; init; }
    public string? ProfilePictureUrl { get; init; }
    public string? UserId { get; init; }
}

/// <summary>A notification (<c>GET notifications</c>). <see cref="CreatedOn"/> is UTC, sent without an offset.</summary>
public sealed record NotificationItem
{
    public Guid Id { get; init; }
    public string Title { get; init; } = "";
    public string Message { get; init; } = "";
    public bool IsRead { get; init; }
    public string? LinkUri { get; init; }
    public DateTime CreatedOn { get; init; }
}

/// <summary><see cref="UpdatedOn"/> is kept as the raw string: it is only compared, never parsed.</summary>
public sealed record GlobalSetting(string Key, string Value, string UpdatedOn);

public sealed record Base64FileUpload(string FileName, string ContentType, string Base64Content);

/// <summary><c>PUT applicationuser/me</c>: null leaves a field unchanged (ApplicationUserSelfUpdateDto).</summary>
public sealed record SelfUpdate(string? Name, string? Surname, string? PhoneNumber, string? Description = null);

public sealed record TwoFactorStatus
{
    public bool IsTwoFactorEnabled { get; init; }
}

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string User = "User";
    public const string Kiosk = "Kiosk";
    public const string Guest = "Guest";
    public const string Reviewer = "Reviewer";
}

/// <summary><c>POST notifications/devices</c>: the app's push token. Platform is "Android" or "Ios".</summary>
public sealed record DeviceRegistration(string Token, string Platform);

/// <summary><c>POST notifications/devices/unregister</c>.</summary>
public sealed record DeviceUnregistration(string Token);

/// <summary>
/// Whether the user gets push messages of one type (<c>GET/PUT notifications/preferences</c>). The type is kept as
/// the API's string, so a type a newer API adds still loads (it shows with its raw name).
/// </summary>
public sealed record NotificationPreference(string Type, bool PushEnabled);

/// <summary>The site search's grouped results (SearchResultsDto, GET api/v1/search).</summary>
public sealed record SearchResults
{
    public string Query { get; init; } = "";
    public IReadOnlyList<SearchMember> Members { get; init; } = [];
    public IReadOnlyList<SearchEvent> Events { get; init; } = [];
    public IReadOnlyList<SearchQuote> Quotes { get; init; } = [];
    public IReadOnlyList<SearchProduct> Products { get; init; } = [];
}

/// <summary>An active member found by the site search (no saldo).</summary>
public sealed record SearchMember(string Id, string UserName, string FullName, string? ProfilePictureUrl);

/// <summary>An event found by the site search.</summary>
public sealed record SearchEvent(Guid Id, string Title, DateTime StartDateTime, DateTime EndDateTime, string? LocationName);

/// <summary>A quote found by the site search; the snippet is a piece of its text around the match.</summary>
public sealed record SearchQuote(Guid Id, string Snippet, DateTime DateSaid);

/// <summary>A product found by the site search.</summary>
public sealed record SearchProduct(Guid Id, string Name, decimal Price);

/// <summary>A saldo transfer you sent or received (GET api/v1/saldotransfer).</summary>
public sealed record SaldoTransferItem
{
    public Guid Id { get; init; }
    public DateTime CreatedOn { get; init; }
    public decimal Amount { get; init; }
    public string? Message { get; init; }
    public string SenderId { get; init; } = "";
    public string SenderName { get; init; } = "";
    public string RecipientId { get; init; } = "";
    public string RecipientName { get; init; } = "";
    /// <summary>True when you received it.</summary>
    public bool Incoming { get; init; }
}

/// <summary>A member you can send saldo to.</summary>
public sealed record SaldoTransferRecipient
{
    public string Id { get; init; } = "";
    public string FullName { get; init; } = "";
}

/// <summary>Sends part of your saldo (POST api/v1/saldotransfer); never more than you have.</summary>
public sealed record SaldoTransferCreate
{
    public string RecipientId { get; init; } = "";
    public decimal Amount { get; init; }
    public string? Message { get; init; }
}

/// <summary><c>GET today</c>: Kassa's "Vandaag" strip. Times are UTC.</summary>
public sealed record TodayOverview
{
    /// <summary>Today in the club's time zone (yyyy-MM-dd): a dismissal holds for this day.</summary>
    public string Date { get; init; } = "";
    /// <summary>Events that still run today, by start.</summary>
    public IReadOnlyList<EventItem> Events { get; init; } = [];
    /// <summary>Date polls you haven't answered, soonest deadline first (at most 3).</summary>
    public IReadOnlyList<EventPollItem> OpenPolls { get; init; } = [];
    /// <summary>Members whose birthday is today (empty from older APIs).</summary>
    public IReadOnlyList<TodayBirthday> Birthdays { get; init; } = [];
}

/// <summary>A member whose birthday is today, on the "Vandaag" strip.</summary>
public sealed record TodayBirthday
{
    public string UserId { get; init; } = "";
    public string Name { get; init; } = "";
    public string? ProfilePictureUrl { get; init; }
}

/// <summary><c>GET yearinreview</c>: whether the Jaaroverzicht (the SPA's <c>/jaaroverzicht</c>) can be opened.</summary>
public sealed record YearInReviewStatus
{
    /// <summary>Members: while it's live; admins: always, as a preview.</summary>
    public bool Available { get; init; }
    public int? Year { get; init; }
    /// <summary>The go-live day admins set (yyyy-MM-dd); null when not scheduled.</summary>
    public string? LiveOn { get; init; }
    public string? AvailableUntil { get; init; }
    /// <summary>Only an admin's preview: members can't open it.</summary>
    public bool IsPreview { get; init; }
}

/// <summary><c>POST topup</c> (admins): adds <see cref="Saldo"/> to the member's saldo, with an optional note.</summary>
public sealed record TopUpCreate(string UserName, decimal Saldo, string? Description);

/// <summary>Who an admin tops up from the app's top-up sheet.</summary>
public sealed record TopUpTarget(string UserId, string UserName, string DisplayName, decimal Saldo);

/// <summary>The status texts of a product wish.</summary>
public static class ProductWishStatus
{
    public const string Open = "open";
    public const string Added = "added";
    public const string Declined = "declined";
}

/// <summary>A product a member would like the bar to sell (GET api/v1/productwish). Times are UTC.</summary>
public sealed record ProductWishItem
{
    public Guid Id { get; init; }
    public string Name { get; init; } = "";
    public string? Note { get; init; }
    public DateTime CreatedOn { get; init; }
    public string CreatedById { get; init; } = "";
    public string? CreatedByName { get; init; }
    /// <summary><see cref="ProductWishStatus"/>: open, added or declined.</summary>
    public string Status { get; init; } = ProductWishStatus.Open;
    public DateTime? StatusChangedOn { get; init; }
    public int VoteCount { get; init; }
    public bool HasVoted { get; init; }
    public bool CanDelete { get; init; }
}

/// <summary>The wishes, most votes first; <see cref="CanManage"/> for admins (they mark wishes as added or declined).</summary>
public sealed record ProductWishList
{
    public IReadOnlyList<ProductWishItem> Items { get; init; } = [];
    public bool CanManage { get; init; }
}

/// <summary>A new wish (POST api/v1/productwish); it starts with your own vote.</summary>
public sealed record ProductWishCreate
{
    public string Name { get; init; } = "";
    public string? Note { get; init; }
}

/// <summary>Admins: the new status of a wish (PUT api/v1/productwish/{id}/status).</summary>
public sealed record ProductWishStatusUpdate
{
    public string Status { get; init; } = "";
}
