using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.TopUps.Commands.ChargeMembers;

/// <summary>
/// Charges the amount to each member as a negative top-up with the description, all in one transaction, records
/// one audit entry for the batch and notifies each member. 409 when a member would go below the MinimumSaldo
/// setting and <see cref="MemberChargeDto.AllowBelowMinimum"/> isn't set.
/// </summary>
public sealed record ChargeMembersCommand(MemberChargeDto Charge) : IRequest<MemberChargeResultDto>;
