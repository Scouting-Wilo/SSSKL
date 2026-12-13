using MediatR;
using SSSKL.Application.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Events.Commands.CreateEvent;

internal sealed class CreateEventHandler(
    IEventRepository eventRepository,
    IRoleRepository roleRepository,
    IApplicationUserRepository userRepository,
    IBlobStorageAgent blobStorageAgent,
    IEventNotifier eventNotifier) : IRequestHandler<CreateEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Event;
        var e = new Event { CreatorId = request.CreatorId };
        EventAccess.ApplyDetails(e, dto);
        await EventAccess.ApplyRequiredRoles(roleRepository, e, dto.RequiredRoles);
        await EventAccess.ApplyOrganisers(userRepository, e, dto.OrganiserIds);
        await ApplyImage(e, dto);

        await eventRepository.Add(e);
        await eventNotifier.NotifyEventChangedAsync();

        var created = await eventRepository.GetExisting(e.Id);
        return created.ToDto(request.CreatorId);
    }

    private async Task ApplyImage(Event e, EventCreateDto dto)
    {
        if (dto.ImageContent == null || dto.ImageContentType == null)
            return;

        var contentType = ContentTypeToExtensionMapper.NormalizeContentType(dto.ImageContentType.MediaType)
            ?? throw new ArgumentException(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(contentType))
            throw new ArgumentException(WebImage.HeicMessage);

        // Re-encoded: metadata (GPS) stripped, orientation applied, at most 2048 px, JPEG.
        await using var jpeg = await WebImage.ReencodeAsync(dto.ImageContent);
        var name = $"{dto.Title}-{Guid.NewGuid()}.{WebImage.Extension}";

        var blobItem = await blobStorageAgent.UploadFileToBlobAsync(name, WebImage.ContentType, jpeg);
        e.Image = EventImage.ToEventImage(blobItem);
    }
}
