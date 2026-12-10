using MediatR;
using SSSKL.Application.Features.Events.Share;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Events.Queries.GetEventSharePage;

internal sealed class GetEventSharePageHandler(IEventRepository eventRepository)
    : IRequestHandler<GetEventSharePageQuery, string?>
{
    public async Task<string?> Handle(GetEventSharePageQuery request, CancellationToken cancellationToken)
    {
        var e = await eventRepository.GetById(request.Id);
        return e == null ? null : EventSharePage.Render(e, request.WebsiteUrl.TrimEnd('/'), request.ShareUrl);
    }
}
