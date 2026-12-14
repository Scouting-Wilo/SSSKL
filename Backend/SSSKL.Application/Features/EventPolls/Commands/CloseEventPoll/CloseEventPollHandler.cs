using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.EventPolls.Commands.CloseEventPoll;

internal sealed class CloseEventPollHandler(
    IEventPollRepository pollRepository,
    IUserRoleProvider roleProvider,
    TimeProvider timeProvider) : IRequestHandler<CloseEventPollCommand, EventPollDto>
{
    public async ValueTask<EventPollDto> Handle(CloseEventPollCommand request, CancellationToken cancellationToken)
    {
        var (poll, isAdmin) = await EventPollAccess.GetVisible(pollRepository, roleProvider, request.Id, request.UserId);
        EventPollAccess.EnsureCanManage(poll, request.UserId, isAdmin, "close");
        if (poll.IsClosed)
            throw new ConflictException("Deze peiling is al gesloten.");
        if (poll.Options.All(o => o.Id != request.OptionId))
            throw new ArgumentException("Kies een van de datums van deze peiling.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        await pollRepository.Close(poll.Id, request.OptionId, now);

        var closed = await pollRepository.GetExisting(poll.Id);
        return closed.ToDto(request.UserId, isAdmin, now);
    }
}
