using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.TopUps.Commands.DeleteTopUp;

internal sealed class DeleteTopUpHandler(
    ITopUpRepository topUpRepository,
    IUserStatRepository userStatRepository,
    IAuditLog auditLog)
    : IRequestHandler<DeleteTopUpCommand>
{
    public async ValueTask<Unit> Handle(DeleteTopUpCommand request, CancellationToken cancellationToken)
    {
        var topUp = await topUpRepository.GetById(request.Id);
        await topUpRepository.Delete(request.Id);
        await userStatRepository.RecalculateByUserId(topUp.User.Id);
        await auditLog.RecordAsync(new AuditRecord(AuditActions.TopUpDeleted, "TopUp", topUp.Id.ToString())
        {
            TargetUserId = topUp.User.Id,
            TargetUserName = topUp.User.UserName,
            Amount = -topUp.Saldo,
            Before = new { saldo = topUp.Saldo, createdOn = topUp.CreatedOn }
        }, cancellationToken);

        return Unit.Value;
    }
}
