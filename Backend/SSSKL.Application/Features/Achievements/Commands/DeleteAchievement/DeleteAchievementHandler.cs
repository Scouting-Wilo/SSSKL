using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Achievements.Commands.DeleteAchievement;

internal sealed class DeleteAchievementHandler(IAchievementRepository achievementRepository)
    : IRequestHandler<DeleteAchievementCommand>
{
    public async ValueTask<Unit> Handle(DeleteAchievementCommand request, CancellationToken cancellationToken)
    {
        await achievementRepository.Delete(request.Id);
        return Unit.Value;
    }
}
