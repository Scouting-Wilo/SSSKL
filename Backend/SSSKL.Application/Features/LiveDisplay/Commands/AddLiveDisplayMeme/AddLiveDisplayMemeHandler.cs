using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.LiveDisplay.Commands.AddLiveDisplayMeme;

internal sealed class AddLiveDisplayMemeHandler(
    ILiveDisplayMemeRepository repository,
    IBlobStorageAgent blobStorageAgent,
    IAuditLog auditLog) : IRequestHandler<AddLiveDisplayMemeCommand, LiveDisplayMemeDto>
{
    public async ValueTask<LiveDisplayMemeDto> Handle(AddLiveDisplayMemeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request.ImageContent);

        var meme = await MemeStore.AddAsync(repository, blobStorageAgent, request.ImageContent, request.ContentType,
            cancellationToken);

        await auditLog.RecordAsync(new AuditRecord(AuditActions.LiveDisplayMemeAdded, "LiveDisplayMeme", meme.Id.ToString(),
            string.IsNullOrWhiteSpace(request.FileName) ? null : request.FileName), cancellationToken);
        return meme.ToDto();
    }
}
