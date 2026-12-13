using MediatR;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Users.Commands.DismissOnboarding;

internal sealed class DismissOnboardingHandler(
    IApplicationUserRepository users,
    TimeProvider timeProvider) : IRequestHandler<DismissOnboardingCommand>
{
    public Task Handle(DismissOnboardingCommand request, CancellationToken cancellationToken) =>
        users.SetOnboardingDismissed(request.UserId, timeProvider.GetUtcNow().UtcDateTime);
}
