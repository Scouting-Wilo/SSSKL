using System.Text.Json.Serialization;
using System.Text.Json;
using SSSKL.Mobile.Domain.Auth;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Domain.Orders;

namespace SSSKL.Mobile.Infrastructure.Serialization;

/// <summary>
/// Source-generated (reflection-free) JSON metadata for everything the app serializes, so the app can
/// be published with Native AOT and full trimming. Add a type here before (de)serializing it.
/// Web defaults: camelCase names, case-insensitive reads, numbers from strings.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(AccessTokenResponse))]
[JsonSerializable(typeof(RefreshRequest))]
[JsonSerializable(typeof(CurrentUser))]
[JsonSerializable(typeof(OrderInitialize))]
[JsonSerializable(typeof(OrderSubmit))]
[JsonSerializable(typeof(OrderPlaced))]
[JsonSerializable(typeof(OrderUndo))]
[JsonSerializable(typeof(OrderCorrectionRequest))]
[JsonSerializable(typeof(List<MonthlySpending>))]
[JsonSerializable(typeof(CalendarFeed))]
[JsonSerializable(typeof(OnboardingState))]
[JsonSerializable(typeof(UserStats))]
[JsonSerializable(typeof(List<AchievementEntry>))]
[JsonSerializable(typeof(GlobalSetting))]
[JsonSerializable(typeof(Base64FileUpload))]
[JsonSerializable(typeof(SelfUpdate))]
[JsonSerializable(typeof(TwoFactorRequest))]
[JsonSerializable(typeof(TwoFactorStatus))]
[JsonSerializable(typeof(List<NotificationItem>))]
[JsonSerializable(typeof(Page<OrderItem>))]
[JsonSerializable(typeof(Page<TopUpItem>))]
[JsonSerializable(typeof(SaldoHistoryPage))]
[JsonSerializable(typeof(TopUpInstructions))]
[JsonSerializable(typeof(Page<SaldoTransferItem>))]
[JsonSerializable(typeof(SaldoTransferItem))]
[JsonSerializable(typeof(List<SaldoTransferRecipient>))]
[JsonSerializable(typeof(SaldoTransferCreate))]
[JsonSerializable(typeof(TodayOverview))]
[JsonSerializable(typeof(YearInReviewStatus))]
[JsonSerializable(typeof(TopUpCreate))]
[JsonSerializable(typeof(TopUpItem))]
[JsonSerializable(typeof(Page<UserSummary>))]
[JsonSerializable(typeof(UserSummary))]
[JsonSerializable(typeof(List<Product>))]
[JsonSerializable(typeof(List<LeaderboardEntry>))]
[JsonSerializable(typeof(List<AchievementListing>))]
[JsonSerializable(typeof(Page<EventItem>))]
[JsonSerializable(typeof(EventItem))]
[JsonSerializable(typeof(EventRsvp))]
[JsonSerializable(typeof(Page<EventPollItem>))]
[JsonSerializable(typeof(EventPollItem))]
[JsonSerializable(typeof(EventPollAnswerBody))]
[JsonSerializable(typeof(EventPollCloseBody))]
[JsonSerializable(typeof(List<PlaceResult>))]
[JsonSerializable(typeof(SearchResults))]
[JsonSerializable(typeof(List<RoleItem>))]
[JsonSerializable(typeof(Page<QuoteItem>))]
[JsonSerializable(typeof(QuoteItem))]
[JsonSerializable(typeof(List<Reaction>))]
[JsonSerializable(typeof(ToggleReaction))]
[JsonSerializable(typeof(DeviceRegistration))]
[JsonSerializable(typeof(DeviceUnregistration))]
[JsonSerializable(typeof(List<NotificationPreference>))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(TokenSet))]
[JsonSerializable(typeof(List<QueuedOrder>))]
[JsonSerializable(typeof(PosSnapshot))]
[JsonSerializable(typeof(string))]
public sealed partial class ApiJsonContext : JsonSerializerContext;
