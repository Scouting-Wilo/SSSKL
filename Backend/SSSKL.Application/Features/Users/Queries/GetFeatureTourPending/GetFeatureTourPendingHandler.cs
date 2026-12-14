using System.Globalization;
using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Queries.GetFeatureTourPending;

internal sealed class GetFeatureTourPendingHandler(
    UserManager<ApplicationUser> userManager,
    IGlobalSettingRepository settings) : IRequestHandler<GetFeatureTourPendingQuery, bool>
{
    public async ValueTask<bool> Handle(GetFeatureTourPendingQuery request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(request.UserId)
                   ?? throw new NotFoundException("ApplicationUser not found");
        if (user.FeatureTourSeenOn is not { } seenOn) return true;

        var resetOn = await GetResetOn();
        return resetOn is not null && seenOn < resetOn;
    }

    /// <summary>The last reset, or null when there was none or the setting isn't a date.</summary>
    private async Task<DateTime?> GetResetOn()
    {
        var value = (await settings.GetByKey(GlobalSettingsKeys.FeatureTourResetOn))?.Value;
        return DateTime.TryParse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var resetOn)
            ? resetOn
            : null;
    }
}
