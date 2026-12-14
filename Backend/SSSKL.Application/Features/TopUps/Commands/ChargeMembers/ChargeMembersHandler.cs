using System.Globalization;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.Logging;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.TopUps.Commands.ChargeMembers;

internal sealed class ChargeMembersHandler(
    IValidator<MemberChargeDto> validator,
    IApplicationUserRepository userRepository,
    IGlobalSettingRepository settingRepository,
    ITopUpRepository topUpRepository,
    IUserNotifier userNotifier,
    IAuditLog auditLog,
    ILogger<ChargeMembersHandler> logger)
    : IRequestHandler<ChargeMembersCommand, MemberChargeResultDto>
{
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");
    public const string SaldoLink = "/orders/saldo";

    public async ValueTask<MemberChargeResultDto> Handle(ChargeMembersCommand request, CancellationToken cancellationToken)
    {
        var plan = await MemberCharges.PlanAsync(request.Charge, validator, userRepository, settingRepository, cancellationToken);
        if (plan.BelowMinimumCount > 0 && !request.Charge.AllowBelowMinimum)
        {
            throw new ConflictException(plan.BelowMinimumCount == 1
                ? "1 lid komt onder het minimumsaldo. Bevestig om toch te boeken."
                : $"{plan.BelowMinimumCount} leden komen onder het minimumsaldo. Bevestig om toch te boeken.");
        }

        var createdOn = DateTime.UtcNow;
        var topUps = plan.Members
            .Select(m => new TopUp
            {
                User = m.User,
                Saldo = -plan.Amount,
                Description = plan.Description,
                CreatedOn = createdOn
            })
            .ToList();

        // All members or none.
        await topUpRepository.CreateRange(topUps);

        await auditLog.RecordAsync(new AuditRecord(AuditActions.TopUpBulkCharged, "TopUp", TargetName: plan.Description)
        {
            Amount = -plan.Total,
            After = new
            {
                description = plan.Description,
                amount = plan.Amount,
                count = plan.Members.Count,
                belowMinimum = plan.BelowMinimumCount,
                members = plan.Members.Select(m => new { id = m.User.Id, name = m.User.FullName }).ToList()
            }
        }, cancellationToken);

        await NotifyAsync(plan);

        return new MemberChargeResultDto
        {
            Count = plan.Members.Count,
            Total = plan.Total,
            BelowMinimumCount = plan.BelowMinimumCount
        };
    }

    private async Task NotifyAsync(MemberCharges.Plan plan)
    {
        // The charge is booked; a failed notification must not turn it into an error for the admin.
        try
        {
            await userNotifier.NotifyManyAsync(
                plan.Members.Select(m => m.User.Id).ToList(),
                "Saldo in rekening gebracht",
                $"{FormatMoney(plan.Amount)} in rekening gebracht: {plan.Description}",
                SaldoLink,
                sendPush: true,
                type: NotificationType.General);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Bulk charge notifications failed for {Count} members", plan.Members.Count);
        }
    }

    internal static string FormatMoney(decimal amount) => amount.ToString("C", Dutch);
}
