using Mediator;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Achievements.Commands.DeleteAchievementEntries;

internal sealed class DeleteAchievementEntriesHandler(IAchievementRepository achievementRepository)
    : IRequestHandler<DeleteAchievementEntriesCommand>
{
    public async ValueTask<Unit> Handle(DeleteAchievementEntriesCommand request, CancellationToken cancellationToken)
    {
        await achievementRepository.DeleteAchievementEntryRange(request.EntryIds.Select(id => new AchievementEntry { Id = id }));
        return Unit.Value;
    }
}
