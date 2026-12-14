using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Users.Commands.MarkFeatureTourSeen;

internal sealed class MarkFeatureTourSeenHandler(
    IApplicationUserRepository users,
    TimeProvider timeProvider) : IRequestHandler<MarkFeatureTourSeenCommand>
{
    public async ValueTask<Unit> Handle(MarkFeatureTourSeenCommand request, CancellationToken cancellationToken)
    {
        await users.SetFeatureTourSeen(request.UserId, timeProvider.GetUtcNow().UtcDateTime);
        return Unit.Value;
    }
}
