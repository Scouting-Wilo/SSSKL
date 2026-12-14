using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Achievements.Commands.AwardAchievement;

internal sealed class AwardAchievementToAllUsersHandler(IAchievementAwarder awarder, IAuditLog auditLog)
    : IRequestHandler<AwardAchievementToAllUsersCommand, int>
{
    public async ValueTask<int> Handle(AwardAchievementToAllUsersCommand request, CancellationToken cancellationToken)
    {
        var awarded = await awarder.AwardToAllUsers(request.AchievementId);
        if (awarded > 0)
            await auditLog.RecordAsync(new AuditRecord(AuditActions.AchievementAwarded, "Achievement", request.AchievementId.ToString())
            {
                After = new { recipients = awarded }
            }, cancellationToken);
        return awarded;
    }
}
