using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.LiveDisplay.Commands.DeleteLiveDisplayMeme;

internal sealed class DeleteLiveDisplayMemeHandler(
    ILiveDisplayMemeRepository repository,
    IBlobStorageAgent blobStorageAgent,
    IAuditLog auditLog) : IRequestHandler<DeleteLiveDisplayMemeCommand>
{
    public async ValueTask<Unit> Handle(DeleteLiveDisplayMemeCommand request, CancellationToken cancellationToken)
    {
        var meme = await repository.GetById(request.Id) ?? throw new NotFoundException("Meme not found");

        await repository.Delete(meme.Id);
        await blobStorageAgent.DeleteFileToBlobAsync(meme.FileName);

        await auditLog.RecordAsync(new AuditRecord(AuditActions.LiveDisplayMemeDeleted, "LiveDisplayMeme", meme.Id.ToString()),
            cancellationToken);
        return Unit.Value;
    }
}
