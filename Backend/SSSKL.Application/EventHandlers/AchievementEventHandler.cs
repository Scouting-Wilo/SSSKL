using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Events;


namespace SSSKL.Application.EventHandlers;

public partial class AchievementEventHandler(
    IAchievementRepository achievementRepository,
    IUserStatRepository userStatRepository,
    IProductUserStatRepository productUserStatRepository,
    IOrderRepository orderRepository,
    IAchievementAwarder achievementAwarder,
    IFeatureSwitches features,
    ILogger<AchievementEventHandler> logger) : 
    INotificationHandler<OrderPlacedEvent>,
    INotificationHandler<TopUpEvent>,
    INotificationHandler<QuoteCreatedEvent>,
    INotificationHandler<QuoteVotedEvent>,
    INotificationHandler<ReactionAddedEvent>
{
    public async ValueTask Handle(OrderPlacedEvent domainEvent, CancellationToken cancellationToken)
    {
        var order = domainEvent.Order;
        var stats = await userStatRepository.GetOrCreateByUserId(order.User.Id);
        
        // Update stats
        stats.TotalSpent += order.Paid;
        stats.TotalOrders += 1;
        stats.TotalItemsBought += order.Amount;
        
        if (!stats.MembershipStartDate.HasValue) 
            stats.MembershipStartDate = domainEvent.OccurredOn;

        if (stats.LastOrderDate.HasValue)
        {
            var diff = (int)(domainEvent.OccurredOn - stats.LastOrderDate.Value).TotalMinutes;
            if (diff < stats.MinMinutesBetweenOrders) stats.MinMinutesBetweenOrders = diff;
        }
        stats.LastOrderDate = domainEvent.OccurredOn;
        
        // Update MaxOrdersPerHour: a count in the database (UserId, CreatedOn index), not the whole order history.
        // Order times are stored in the server's local time, so the window starts from the order's own time.
        var placedOn = order.CreatedOn == default ? DateTime.Now : order.CreatedOn;
        var recentOrdersCount = await orderRepository.GetPersonalCountSince(order.User.Id, placedOn.AddHours(-1));
        if (recentOrdersCount > stats.MaxOrdersPerHour) stats.MaxOrdersPerHour = recentOrdersCount;

        UpdateStreak(stats, domainEvent.OccurredOn);
        await userStatRepository.Update(stats);

        if (order.Product != null)
        {
            var productStats = await productUserStatRepository.GetOrCreate(order.User.Id, order.Product.Id);
            productStats.TotalAmount += order.Amount;
            productStats.TotalOrders += 1;
            productStats.TotalSpent += order.Paid;
            productStats.LastOrderDate = domainEvent.OccurredOn;
            await productUserStatRepository.Update(productStats);
        }
        
        await CheckAndAwardAchievements(order.User.Id, stats);
    }

    public async ValueTask Handle(TopUpEvent domainEvent, CancellationToken cancellationToken)
    {
        var topUp = domainEvent.TopUp;
        var stats = await userStatRepository.GetOrCreateByUserId(topUp.User.Id);
        
        // Update stats
        stats.TotalTopUp += topUp.Saldo;
        if (topUp.Saldo > stats.MaxSingleTopUp) stats.MaxSingleTopUp = topUp.Saldo;

        if (stats.LastTopUpDate.HasValue)
        {
            var diff = (int)(domainEvent.OccurredOn - stats.LastTopUpDate.Value).TotalMinutes;
            if (diff < stats.MinMinutesBetweenTopUp) stats.MinMinutesBetweenTopUp = diff;
        }
        stats.LastTopUpDate = domainEvent.OccurredOn;


        UpdateStreak(stats, domainEvent.OccurredOn);
        await userStatRepository.Update(stats);

        await CheckAndAwardAchievements(topUp.User.Id, stats);
    }

    public async ValueTask Handle(QuoteCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        var quote = domainEvent.Quote;
        var stats = await userStatRepository.GetOrCreateByUserId(quote.CreatedById);
        
        stats.QuoteCount += 1;
        UpdateStreak(stats, domainEvent.OccurredOn);
        
        await userStatRepository.Update(stats);
        await CheckAndAwardAchievements(quote.CreatedById, stats);
    }

    public async ValueTask Handle(QuoteVotedEvent domainEvent, CancellationToken cancellationToken)
    {
        var vote = domainEvent.Vote;
        var stats = await userStatRepository.GetOrCreateByUserId(vote.UserId);
        
        stats.QuoteVotesGiven += 1;
        UpdateStreak(stats, domainEvent.OccurredOn);
        await userStatRepository.Update(stats);

        // Also update QuoteVotesReceived for authors
        if (vote.Quote?.Authors != null)
        {
            foreach (var authorId in vote.Quote.Authors.Select(author => author.ApplicationUserId).OfType<string>())
            {
                var authorStats = await userStatRepository.GetOrCreateByUserId(authorId);
                authorStats.QuoteVotesReceived += 1;
                await userStatRepository.Update(authorStats);
                await CheckAndAwardAchievements(authorId, authorStats);
            }
        }
        
        await CheckAndAwardAchievements(vote.UserId, stats);
    }

    public async ValueTask Handle(ReactionAddedEvent domainEvent, CancellationToken cancellationToken)
    {
        var reaction = domainEvent.Reaction;
        var stats = await userStatRepository.GetOrCreateByUserId(reaction.UserId);
        
        stats.ReactionCount += 1;
        UpdateStreak(stats, domainEvent.OccurredOn);
        
        await userStatRepository.Update(stats);
        await CheckAndAwardAchievements(reaction.UserId, stats);
    }

    /// <summary>Changes the streak in memory; the caller saves the stats once.</summary>
    private static void UpdateStreak(UserStat stats, DateTime occurredOn)
    {
        if (!stats.LastActivityDate.HasValue)
        {
            stats.CurrentStreak = 1;
        }
        else
        {
            var lastDate = stats.LastActivityDate.Value.Date;
            var currentDate = occurredOn.Date;
            var diff = (currentDate - lastDate).Days;

            if (diff == 1)
            {
                stats.CurrentStreak += 1;
            }
            else if (diff > 1)
            {
                stats.CurrentStreak = 1;
            }
        }

        stats.LastActivityDate = occurredOn;
    }

    private async Task CheckAndAwardAchievements(string userId, UserStat stats)
    {
        // Stats keep counting while admins have switched achievements off; nothing is awarded until it is back on.
        if (!await features.IsEnabledAsync(AppFeatures.Achievements))
            return;

        var uncompletedAchievements = await achievementRepository.GetUncompletedAchievementsForUser(stats.UserId);
        
        var earned = uncompletedAchievements
            .Where(achievement => achievement.AutoAchieve && AchievementRulesUtil.CheckStatAchievement(achievement, stats));
        foreach (var achievement in earned)
        {
            LogAwarding(logger, achievement.Name, userId);
            await achievementAwarder.AwardToUser(userId, achievement.Id);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Awarding achievement {AchievementName} to user {UserId}")]
    private static partial void LogAwarding(ILogger logger, string achievementName, string userId);
}
