using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Notifications.Commands.UnsubscribePush;

internal sealed class UnsubscribePushHandler(IPushSubscriptionRepository pushSubscriptionRepository)
    : IRequestHandler<UnsubscribePushCommand>
{
    public async ValueTask<Unit> Handle(UnsubscribePushCommand request, CancellationToken cancellationToken)
    {
        await pushSubscriptionRepository.Delete(request.UserId, request.Endpoint);
        return Unit.Value;
    }
}
