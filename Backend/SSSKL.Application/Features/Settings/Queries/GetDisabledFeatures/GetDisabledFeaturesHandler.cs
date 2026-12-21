using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Settings.Queries.GetDisabledFeatures;

internal sealed class GetDisabledFeaturesHandler(IFeatureSwitches features)
    : IRequestHandler<GetDisabledFeaturesQuery, IReadOnlyList<string>>
{
    public async ValueTask<IReadOnlyList<string>> Handle(GetDisabledFeaturesQuery request, CancellationToken cancellationToken)
    {
        var disabled = await features.GetDisabledAsync(cancellationToken);
        return AppFeatures.All.Where(disabled.Contains).ToList();
    }
}
