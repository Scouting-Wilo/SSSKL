using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.YearInReview.Queries.GetYearInReview;

/// <summary>
/// The member's year in numbers. <paramref name="Year"/> null: the Jaaroverzicht's year (404 when it isn't open).
/// The current year is always allowed (the "Dit jaar" statistics); other years only when they are the open review year
/// (admins: the review year as a preview).
/// </summary>
public sealed record GetYearInReviewQuery(string UserId, int? Year = null) : IRequest<YearInReviewDto>;
