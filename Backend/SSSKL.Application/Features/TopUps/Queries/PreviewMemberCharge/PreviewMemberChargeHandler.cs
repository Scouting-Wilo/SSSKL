using FluentValidation;
using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.TopUps.Queries.PreviewMemberCharge;

internal sealed class PreviewMemberChargeHandler(
    IValidator<MemberChargeDto> validator,
    IApplicationUserRepository userRepository,
    IGlobalSettingRepository settingRepository)
    : IRequestHandler<PreviewMemberChargeQuery, MemberChargePreviewDto>
{
    public async ValueTask<MemberChargePreviewDto> Handle(PreviewMemberChargeQuery request, CancellationToken cancellationToken)
    {
        var plan = await MemberCharges.PlanAsync(request.Charge, validator, userRepository, settingRepository, cancellationToken);
        return plan.ToPreview();
    }
}
