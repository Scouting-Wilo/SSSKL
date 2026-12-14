using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Queries.GetOnboarding;

internal sealed class GetOnboardingHandler(
    UserManager<ApplicationUser> userManager,
    IPushSubscriptionRepository pushSubscriptions,
    IDevicePushTokenRepository devicePushTokens) : IRequestHandler<GetOnboardingQuery, OnboardingDto>
{
    public async ValueTask<OnboardingDto> Handle(GetOnboardingQuery request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(request.UserId)
                   ?? throw new NotFoundException("ApplicationUser not found");

        var hasPush = (await pushSubscriptions.GetForUser(user.Id)).Count > 0
                      || (await devicePushTokens.GetForUser(user.Id)).Count > 0;

        return new OnboardingDto
        {
            HasPasskey = (await userManager.GetPasskeysAsync(user)).Count > 0,
            HasPush = hasPush,
            HasProfilePicture = user.ProfileImageId != null,
            HasCalendarFeed = user.CalendarFeedToken != null,
            Dismissed = user.OnboardingDismissedOn != null
        };
    }
}
