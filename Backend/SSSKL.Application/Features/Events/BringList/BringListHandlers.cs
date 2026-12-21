using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Events.BringList;

/// <summary>Shared checks: the event must be visible to the user; managing needs an organiser or admin.</summary>
internal static class BringListAccess
{
    public static async Task<(Event Event, bool CanManage)> Get(
        IEventRepository events, IUserRoleProvider roleProvider, Guid eventId, string userId)
    {
        var e = await events.GetVisible(roleProvider, eventId, userId);
        var (_, isAdmin) = await EventAccess.GetUserAccess(roleProvider, userId);
        return (e, isAdmin || e.IsOrganiser(userId));
    }

    public static async Task<EventBringItem> GetItem(IEventBringItemRepository items, Guid eventId, Guid itemId)
    {
        var item = await items.GetById(itemId);
        return item != null && item.EventId == eventId ? item : throw new NotFoundException("Item not found");
    }
}

internal sealed class GetBringListHandler(IEventRepository events, IEventBringItemRepository items, IUserRoleProvider roleProvider)
    : IRequestHandler<GetBringListQuery, EventBringListDto>
{
    public async ValueTask<EventBringListDto> Handle(GetBringListQuery request, CancellationToken cancellationToken)
    {
        var (_, canManage) = await BringListAccess.Get(events, roleProvider, request.EventId, request.UserId);
        var list = await items.GetForEvent(request.EventId);
        return new EventBringListDto { Items = list.Select(i => i.ToDto()).ToList(), CanManage = canManage };
    }
}

internal sealed class AddBringItemHandler(
    IEventRepository events, IEventBringItemRepository items, IUserRoleProvider roleProvider, IEventNotifier eventNotifier)
    : IRequestHandler<AddBringItemCommand, EventBringItemDto>
{
    public const int MaxItems = 50;

    public async ValueTask<EventBringItemDto> Handle(AddBringItemCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0)
            throw new ArgumentException("Vul in wat er mee moet.");
        if (name.Length > EventBringItem.MaxNameLength)
            throw new ArgumentException($"Houd het kort: hooguit {EventBringItem.MaxNameLength} tekens.");

        var (_, canManage) = await BringListAccess.Get(events, roleProvider, request.EventId, request.UserId);
        if (!canManage)
            throw new UnauthorizedAccessException("Only an organiser or an admin can change the bring list.");
        if ((await items.GetForEvent(request.EventId)).Count >= MaxItems)
            throw new ConflictException($"De lijst heeft al {MaxItems} dingen.");

        var item = new EventBringItem { EventId = request.EventId, Name = name };
        await items.Add(item);
        await eventNotifier.NotifyEventChangedAsync();
        return item.ToDto();
    }
}

internal sealed class DeleteBringItemHandler(
    IEventRepository events, IEventBringItemRepository items, IUserRoleProvider roleProvider, IEventNotifier eventNotifier)
    : IRequestHandler<DeleteBringItemCommand>
{
    public async ValueTask<Unit> Handle(DeleteBringItemCommand request, CancellationToken cancellationToken)
    {
        var (_, canManage) = await BringListAccess.Get(events, roleProvider, request.EventId, request.UserId);
        if (!canManage)
            throw new UnauthorizedAccessException("Only an organiser or an admin can change the bring list.");
        await BringListAccess.GetItem(items, request.EventId, request.ItemId);

        await items.Delete(request.ItemId);
        await eventNotifier.NotifyEventChangedAsync();
        return Unit.Value;
    }
}

internal sealed class ClaimBringItemHandler(
    IEventRepository events, IEventBringItemRepository items, IUserRoleProvider roleProvider, IEventNotifier eventNotifier,
    TimeProvider timeProvider)
    : IRequestHandler<ClaimBringItemCommand, EventBringItemDto>
{
    public async ValueTask<EventBringItemDto> Handle(ClaimBringItemCommand request, CancellationToken cancellationToken)
    {
        var (_, canManage) = await BringListAccess.Get(events, roleProvider, request.EventId, request.UserId);
        var item = await BringListAccess.GetItem(items, request.EventId, request.ItemId);

        if (request.Claim)
        {
            if (!await items.TryClaim(item.Id, request.UserId, timeProvider.GetUtcNow().UtcDateTime))
                throw new ConflictException("Iemand anders neemt dit al mee.");
        }
        else if (item.ClaimedById != null)
        {
            if (item.ClaimedById != request.UserId && !canManage)
                throw new UnauthorizedAccessException("Only the member who claimed it, an organiser or an admin can free it.");
            await items.Unclaim(item.Id, canManage ? null : request.UserId);
        }

        await eventNotifier.NotifyEventChangedAsync();
        var updated = (await items.GetForEvent(request.EventId)).Single(i => i.Id == item.Id);
        return updated.ToDto();
    }
}
