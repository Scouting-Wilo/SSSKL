using Mediator;
using SSSKL.Application.Features.EventPolls;
using SSSKL.Application.Shared;
using SSSKL.Application.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Events.Commands.CreateEvent;

internal sealed class CreateEventHandler(
    IEventRepository eventRepository,
    IRoleRepository roleRepository,
    IApplicationUserRepository userRepository,
    IBlobStorageAgent blobStorageAgent,
    IEventNotifier eventNotifier,
    IEventPollRepository pollRepository,
    IUserRoleProvider roleProvider) : IRequestHandler<CreateEventCommand, EventDto>
{
    public async ValueTask<EventDto> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Event;
        if (dto.PollId is { } pollId)
        {
            await EnsureCanPlanFromPoll(pollId, request.CreatorId);
        }

        var e = new Event { CreatorId = request.CreatorId };
        EventAccess.ApplyDetails(e, dto);
        await EventAccess.ApplyRequiredRoles(roleRepository, e, dto.RequiredRoles);
        await EventAccess.ApplyOrganisers(userRepository, e, dto.OrganiserIds);
        await ApplyImage(e, dto);

        await eventRepository.Add(e);
        if (dto.PollId is { } plannedPollId)
        {
            await pollRepository.LinkEvent(plannedPollId, e.Id);
        }
        await eventNotifier.NotifyEventChangedAsync();

        var created = await eventRepository.GetExisting(e.Id);
        return created.ToDto(request.CreatorId);
    }

    /// <summary>Only the poll's creator or an admin plans its event, once, after closing it.</summary>
    private async Task EnsureCanPlanFromPoll(Guid pollId, string userId)
    {
        var (poll, isAdmin) = await EventPollAccess.GetVisible(pollRepository, roleProvider, pollId, userId);
        EventPollAccess.EnsureCanManage(poll, userId, isAdmin, "plan an event from");
        if (!poll.IsClosed)
            throw new ConflictException("Sluit de peiling voordat je het evenement aanmaakt.");
        if (poll.EventId.HasValue)
            throw new ConflictException("Voor deze peiling is al een evenement aangemaakt.");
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
