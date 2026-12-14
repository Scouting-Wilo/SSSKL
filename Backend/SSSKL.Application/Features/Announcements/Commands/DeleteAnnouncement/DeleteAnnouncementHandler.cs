using Mediator;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Announcements.Commands.DeleteAnnouncement;

internal sealed class DeleteAnnouncementHandler(IAnnouncementRepository announcementRepository)
    : IRequestHandler<DeleteAnnouncementCommand>
{
    public async ValueTask<Unit> Handle(DeleteAnnouncementCommand request, CancellationToken cancellationToken)
    {
        await announcementRepository.GetExisting(request.Id);
        await announcementRepository.Delete(request.Id);

        return Unit.Value;
    }
}
