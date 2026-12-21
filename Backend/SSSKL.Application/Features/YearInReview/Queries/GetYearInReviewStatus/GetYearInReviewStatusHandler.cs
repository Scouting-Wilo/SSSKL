using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.YearInReview.Queries.GetYearInReviewStatus;

internal sealed class GetYearInReviewStatusHandler(
    IGlobalSettingRepository settings,
    IUserRoleProvider roles,
    TimeProvider timeProvider,
    IFeatureSwitches features) : IRequestHandler<GetYearInReviewStatusQuery, YearInReviewStatusDto>
{
    public async ValueTask<YearInReviewStatusDto> Handle(GetYearInReviewStatusQuery request, CancellationToken cancellationToken)
    {
        var window = await YearInReviewWindow.GetAsync(settings, roles, features, request.UserId, timeProvider.GetUtcNow().UtcDateTime);
        return new YearInReviewStatusDto
        {
            Available = window.Available,
            Year = window.Available ? window.ReviewYear : null,
            LiveOn = window.LiveOn is { } liveOn ? YearInReviewSchedule.Format(liveOn) : null,
            AvailableUntil = window.LiveOn is { } day ? YearInReviewSchedule.Format(YearInReviewSchedule.LastDay(day)) : null,
            IsPreview = window.Available && !window.IsOpen
        };
    }
}
