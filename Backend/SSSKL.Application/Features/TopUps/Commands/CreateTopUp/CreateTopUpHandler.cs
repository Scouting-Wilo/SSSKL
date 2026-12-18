using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Events;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Telemetry;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Events;

namespace SSSKL.Application.Features.TopUps.Commands.CreateTopUp;

internal sealed class CreateTopUpHandler(
    ITopUpRepository topUpRepository,
    IApplicationUserRepository applicationUserRepository,
    IDomainEventDispatcher eventDispatcher,
    IAuditLog auditLog,
    IAdminAlerts adminAlerts)
    : IRequestHandler<CreateTopUpCommand, TopUpDto>
{
    public async ValueTask<TopUpDto> Handle(CreateTopUpCommand request, CancellationToken cancellationToken)
    {
        // Load the real user so EF Core can track and update it correctly.
        // Throws NotFoundException for an unknown username.
        var user = await applicationUserRepository.GetByUsername(request.UserName);

        var topUp = new TopUp
        {
            User = user,
            Saldo = request.Saldo,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim()
        };

        await topUpRepository.Create(topUp);
        SssklTelemetry.RecordTopUp(topUp.Saldo);
        await auditLog.RecordAsync(new AuditRecord(AuditActions.TopUpCreated, "TopUp", topUp.Id.ToString())
        {
            TargetUserId = user.Id,
            TargetUserName = user.UserName,
            Amount = topUp.Saldo,
            After = new { saldo = topUp.Saldo, description = topUp.Description }
        }, cancellationToken);
        await adminAlerts.TopUpBookedAsync(user.Id, user.UserName, topUp.Saldo, cancellationToken);
        await eventDispatcher.DispatchAsync(new TopUpEvent(topUp));

        return topUp.ToDto();
    }
}
