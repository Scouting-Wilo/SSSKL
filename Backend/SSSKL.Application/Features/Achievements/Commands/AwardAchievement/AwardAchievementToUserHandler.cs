using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Achievements.Commands.AwardAchievement;

internal sealed class AwardAchievementToUserHandler(IAchievementAwarder awarder, IAuditLog auditLog)
    : IRequestHandler<AwardAchievementToUserCommand, bool>
{
    public async ValueTask<bool> Handle(AwardAchievementToUserCommand request, CancellationToken cancellationToken)
    {
        var awarded = await awarder.AwardToUser(request.UserId, request.AchievementId);
        if (awarded)
            await auditLog.RecordAsync(new AuditRecord(AuditActions.AchievementAwarded, "Achievement", request.AchievementId.ToString())
            {
                TargetUserId = request.UserId
            }, cancellationToken);
        return awarded;
    }
}
