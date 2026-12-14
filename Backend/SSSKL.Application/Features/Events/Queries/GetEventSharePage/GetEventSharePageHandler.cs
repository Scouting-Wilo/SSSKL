using Mediator;
using SSSKL.Application.Features.Events.Share;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Events.Queries.GetEventSharePage;

internal sealed class GetEventSharePageHandler(IEventRepository eventRepository)
    : IRequestHandler<GetEventSharePageQuery, string?>
{
    public async ValueTask<string?> Handle(GetEventSharePageQuery request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetById(request.Id);
        // Crawlers are signed out: a role-restricted event gets no preview (the link then redirects to the site)
        return e == null || e.RequiredRoles.Count > 0 ? null : EventSharePage.Render(e, request.WebsiteUrl.TrimEnd('/'), request.ShareUrl);
    }
}
