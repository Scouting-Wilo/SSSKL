using Mediator;
using SSSKL.Contracts.Dto;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Reactions.Queries.GetReactionTimeline;

internal sealed class GetReactionTimelineHandler(IReactionRepository reactionRepository, ReactionAccess reactionAccess)
    : IRequestHandler<GetReactionTimelineQuery, IReadOnlyList<ReactionDto>>
{
    public async ValueTask<IReadOnlyList<ReactionDto>> Handle(GetReactionTimelineQuery request, CancellationToken cancellationToken)
    {
        var (hiddenRootIds, hideQuotes, hideEvents) = await reactionAccess.GetTimelineFilter(request.UserId);
        var reactions = await reactionRepository.GetTimeline(request.Skip, request.Take, hiddenRootIds, hideQuotes, hideEvents);
        return reactions.Select(r => r.ToDto()).ToList();
    }
}
