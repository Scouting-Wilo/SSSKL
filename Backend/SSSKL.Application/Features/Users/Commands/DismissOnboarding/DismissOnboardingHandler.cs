using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Users.Commands.DismissOnboarding;

internal sealed class DismissOnboardingHandler(
    IApplicationUserRepository users,
    TimeProvider timeProvider) : IRequestHandler<DismissOnboardingCommand>
{
    public async ValueTask<Unit> Handle(DismissOnboardingCommand request, CancellationToken cancellationToken)
    {
        await users.SetOnboardingDismissed(request.UserId, timeProvider.GetUtcNow().UtcDateTime);
        return Unit.Value;
    }
}
