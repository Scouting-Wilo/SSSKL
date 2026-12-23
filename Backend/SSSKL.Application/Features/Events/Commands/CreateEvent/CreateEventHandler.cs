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
    IUserRoleProvider roleProvider,
    IUserNotifier userNotifier,
    TimeProvider timeProvider,
    ILogger<CreateEventHandler> logger) : IRequestHandler<CreateEventCommand, EventDto>
{
    public async ValueTask<EventDto> Handle(CreateEventCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Event;
        if (dto.PollId is { } pollId)
        {
            await EnsureCanPlanFromPoll(pollId, request.CreatorId);
        }

        // "Herhalen": the same event on every date of the series, each a separate event (offset zero is this one).
        var offsets = dto.RepeatUntil is { } until && dto.StartDateTime is { } start
            ? EventRecurrence.Offsets(start, dto.Repeat, EventRecurrence.UntilDay(until))
            : [TimeSpan.Zero];

        await using var image = await ReencodeImage(dto);
        Guid? firstId = null;
        foreach (var offset in offsets)
        {
            var e = new Event { CreatorId = request.CreatorId };
            EventAccess.ApplyDetails(e, dto);
            e.StartDateTime += offset;
            e.EndDateTime += offset;
            e.ResponseDeadline += offset;
            await EventAccess.ApplyRequiredRoles(roleRepository, e, dto.RequiredRoles);
            await EventAccess.ApplyOrganisers(userRepository, e, dto.OrganiserIds);
            // A copy of the picture per event: replacing one event's picture deletes its file.
            await ApplyImage(e, dto.Title, image);

            await eventRepository.Add(e);
            firstId ??= e.Id;
        }

        if (dto.PollId is { } plannedPollId)
        {
            await pollRepository.LinkEvent(plannedPollId, firstId!.Value);
        }
        await eventNotifier.NotifyEventChangedAsync();

        var created = await eventRepository.GetExisting(firstId!.Value);
        try
        {
            // One notification for a series, about its first date.
            await EventNotifications.NotifyNewAsync(created, offsets.Count, request.CreatorId, userRepository, roleRepository,
                userNotifier, timeProvider.GetUtcNow().UtcDateTime);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Notifying members about new event {EventId} failed", created.Id);
        }
        var result = created.ToDto(request.CreatorId);
        result.CreatedCount = offsets.Count;
        return result;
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

    private static async Task<MemoryStream?> ReencodeImage(EventCreateDto dto)
    {
        if (dto.ImageContent == null || dto.ImageContentType == null)
            return null;

        var contentType = ContentTypeToExtensionMapper.NormalizeContentType(dto.ImageContentType.MediaType)
            ?? throw new ArgumentException(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(contentType))
            throw new ArgumentException(WebImage.HeicMessage);

        // Re-encoded: metadata (GPS) stripped, orientation applied, at most 2048 px, JPEG.
        return await WebImage.ReencodeAsync(dto.ImageContent);
    }

    private async Task ApplyImage(Event e, string title, MemoryStream? jpeg)
    {
        if (jpeg == null)
            return;

        jpeg.Position = 0;
        var name = $"{title}-{Guid.NewGuid()}.{WebImage.Extension}";
        var blobItem = await blobStorageAgent.UploadFileToBlobAsync(name, WebImage.ContentType, jpeg);
        e.Image = EventImage.ToEventImage(blobItem);
    }
}
