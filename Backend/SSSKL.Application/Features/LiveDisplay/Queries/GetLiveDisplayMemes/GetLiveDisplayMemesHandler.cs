using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.LiveDisplay.Queries.GetLiveDisplayMemes;

internal sealed class GetLiveDisplayMemesHandler(ILiveDisplayMemeRepository repository)
    : IRequestHandler<GetLiveDisplayMemesQuery, IReadOnlyList<LiveDisplayMemeDto>>
{
    public async ValueTask<IReadOnlyList<LiveDisplayMemeDto>> Handle(GetLiveDisplayMemesQuery request,
        CancellationToken cancellationToken)
    {
        var memes = await repository.GetAll();
        return memes.Select(m => m.ToDto()).ToList();
    }
}
