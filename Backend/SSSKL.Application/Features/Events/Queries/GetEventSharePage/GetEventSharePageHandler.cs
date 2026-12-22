using Mediator;
using SSSKL.Application.Features.Events.Share;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Events.Queries.GetEventSharePage;

internal sealed class GetEventSharePageHandler(IEventRepository eventRepository, IFeatureSwitches features)
    : IRequestHandler<GetEventSharePageQuery, string?>
{
    public async ValueTask<string?> Handle(GetEventSharePageQuery request, CancellationToken cancellationToken)
    {
        // Events switched off: no previews either, like the gated events API.
        if (!await features.IsEnabledAsync(AppFeatures.Events, cancellationToken))
            return null;

        var e = await eventRepository.GetById(request.Id);
        // Crawlers are signed out: a role-restricted event gets no preview (the link then redirects to the site)
        return e == null || e.RequiredRoles.Count > 0 ? null : EventSharePage.Render(e, request.WebsiteUrl.TrimEnd('/'), request.ShareUrl);
    }
}
