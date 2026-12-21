using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.YearInReview.Queries.GetYearInReview;

internal sealed class GetYearInReviewHandler(
    IYearInReviewRepository repository,
    IApplicationUserRepository users,
    IGlobalSettingRepository settings,
    IUserRoleProvider roles,
    TimeProvider timeProvider,
    IFeatureSwitches features) : IRequestHandler<GetYearInReviewQuery, YearInReviewDto>
{
    internal const string NotAvailableMessage = "Het jaaroverzicht is nog niet beschikbaar.";
    internal const int TopProductCount = 3;

    public async ValueTask<YearInReviewDto> Handle(GetYearInReviewQuery request, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var window = await YearInReviewWindow.GetAsync(settings, roles, features, request.UserId, nowUtc);
        var year = request.Year ?? (window.Available ? window.ReviewYear : throw new NotFoundException(NotAvailableMessage));
        var allowed = year == window.Today.Year || (year == window.ReviewYear && window.Available);
        if (!allowed)
            throw new NotFoundException(NotAvailableMessage);

        var user = await users.GetById(request.UserId);
        var (fromUtc, toUtc) = YearInReviewSchedule.YearBounds(year);
        var orders = await repository.GetOrders(request.UserId, fromUtc, toUtc);

        var dto = new YearInReviewDto
        {
            Year = year,
            DisplayName = string.IsNullOrWhiteSpace(user.Name) ? user.UserName ?? string.Empty : user.Name,
            TotalOrders = orders.Count,
            TotalItems = orders.Sum(o => o.Amount),
            TotalSpent = orders.Sum(o => o.Paid),
            TotalTopUp = await repository.GetTopUpTotal(request.UserId, fromUtc, toUtc),
            EventsAttended = await repository.CountEventsAttended(request.UserId, fromUtc, toUtc, nowUtc),
            TopProducts = orders
                .GroupBy(o => o.ProductId?.ToString() ?? o.ProductName)
                .Select(g => new YearInReviewProductDto
                {
                    Name = g.Last().ProductName,
                    Items = g.Sum(o => o.Amount),
                    Spent = g.Sum(o => o.Paid),
                    ImageUrl = g.Last().ProductImageId is { } imageId ? $"/api/v1/blob/product/image/{imageId}" : null
                })
                .OrderByDescending(p => p.Items)
                .ThenByDescending(p => p.Spent)
                .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(TopProductCount)
                .ToList()
        };

        var evenings = orders
            .GroupBy(o => YearInReviewSchedule.Evening(o.CreatedOn))
            .Select(g => (Day: g.Key, Items: g.Sum(o => o.Amount), Spent: g.Sum(o => o.Paid)))
            .OrderBy(e => e.Day)
            .ToList();
        dto.ActiveDays = evenings.Count;
        if (evenings.Count > 0)
        {
            var busiest = evenings.OrderByDescending(e => e.Items).ThenByDescending(e => e.Spent).ThenBy(e => e.Day).First();
            dto.BusiestEvening = new YearInReviewEveningDto
            {
                Date = YearInReviewSchedule.Format(busiest.Day),
                Items = busiest.Items,
                Spent = busiest.Spent
            };
            var (streak, streakFrom, streakTo) = LongestStreak(evenings.Select(e => e.Day).ToList());
            dto.LongestStreak = streak;
            dto.LongestStreakFrom = YearInReviewSchedule.Format(streakFrom);
            dto.LongestStreakTo = YearInReviewSchedule.Format(streakTo);
        }

        if (dto.TotalItems > 0)
        {
            var totals = await repository.GetItemTotalsPerUser(fromUtc, toUtc);
            dto.Rank = 1 + totals.Count(t => t > dto.TotalItems);
            dto.RankOf = totals.Count;
        }

        if (await repository.GetBestQuote(request.UserId, fromUtc, toUtc) is { } quote)
        {
            dto.BestQuote = new YearInReviewQuoteDto { Id = quote.Id, Text = quote.Text, Votes = quote.Votes };
        }

        return dto;
    }

    /// <summary>The longest run of consecutive days in <paramref name="days"/> (sorted, distinct), the first run on a tie.</summary>
    internal static (int Length, DateOnly From, DateOnly To) LongestStreak(IReadOnlyList<DateOnly> days)
    {
        var best = (Length: 1, From: days[0], To: days[0]);
        var start = days[0];
        for (var i = 1; i < days.Count; i++)
        {
            if (days[i].DayNumber != days[i - 1].DayNumber + 1)
                start = days[i];
            var length = days[i].DayNumber - start.DayNumber + 1;
            if (length > best.Length)
                best = (length, start, days[i]);
        }
        return best;
    }
}
