using MediatR;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Users.Commands.MarkFeatureTourSeen;

internal sealed class MarkFeatureTourSeenHandler(
    IApplicationUserRepository users,
    TimeProvider timeProvider) : IRequestHandler<MarkFeatureTourSeenCommand>
{
    public Task Handle(MarkFeatureTourSeenCommand request, CancellationToken cancellationToken) =>
        users.SetFeatureTourSeen(request.UserId, timeProvider.GetUtcNow().UtcDateTime);
}
