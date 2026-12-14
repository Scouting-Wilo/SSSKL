using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.TopUps.Queries.PreviewMemberCharge;

/// <summary>Who would be charged and whose saldo would go below the MinimumSaldo setting. Changes nothing.</summary>
public sealed record PreviewMemberChargeQuery(MemberChargeDto Charge) : IRequest<MemberChargePreviewDto>;
