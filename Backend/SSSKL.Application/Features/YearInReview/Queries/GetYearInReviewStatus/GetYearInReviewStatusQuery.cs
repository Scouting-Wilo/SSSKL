using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.YearInReview.Queries.GetYearInReviewStatus;

public sealed record GetYearInReviewStatusQuery(string UserId) : IRequest<YearInReviewStatusDto>;
