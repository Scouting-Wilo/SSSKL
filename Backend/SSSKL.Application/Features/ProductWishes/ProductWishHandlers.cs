using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.ProductWishes;

internal static class ProductWishAccess
{
    public const string LinkUri = "/product-wishes";

    public static async Task<bool> IsAdmin(IUserRoleProvider roleProvider, string userId) =>
        (await roleProvider.GetRoles(userId)).Contains(Roles.Admin);

    public static async Task<ProductWishWithVotes> GetExisting(IProductWishRepository wishes, Guid id, string userId) =>
        await wishes.GetById(id, userId) ?? throw new NotFoundException("Product wish not found");
}

internal sealed class GetProductWishesHandler(IProductWishRepository wishes, IUserRoleProvider roleProvider)
    : IRequestHandler<GetProductWishesQuery, ProductWishListDto>
{
    /// <summary>Enough for any club; the list isn't paged.</summary>
    public const int MaxItems = 200;

    public async ValueTask<ProductWishListDto> Handle(GetProductWishesQuery request, CancellationToken cancellationToken)
    {
        var status = ProductWishMappings.Parse(request.Status, allowAll: true);
        var isAdmin = await ProductWishAccess.IsAdmin(roleProvider, request.UserId);
        var items = await wishes.GetAll(status, request.UserId, MaxItems);
        return new ProductWishListDto
        {
            Items = items.Select(i => i.ToDto(request.UserId, isAdmin)).ToList(),
            CanManage = isAdmin,
        };
    }
}

internal sealed class CreateProductWishHandler(IProductWishRepository wishes, IUserRoleProvider roleProvider)
    : IRequestHandler<CreateProductWishCommand, ProductWishDto>
{
    /// <summary>Open wishes one member may have at a time, so the list stays readable.</summary>
    public const int MaxOpenPerUser = 5;

    public async ValueTask<ProductWishDto> Handle(CreateProductWishCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim() ?? "";
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (name.Length == 0)
            throw new ArgumentException("Vul in welk product je wilt.");
        if (name.Length > ProductWish.MaxNameLength)
            throw new ArgumentException($"Houd de naam kort: hooguit {ProductWish.MaxNameLength} tekens.");
        if (note?.Length > ProductWish.MaxNoteLength)
            throw new ArgumentException($"De toelichting mag hooguit {ProductWish.MaxNoteLength} tekens zijn.");

        if (await wishes.FindOpenByName(name) != null)
            throw new ConflictException("Deze wens staat er al: stem erop.");
        if (await wishes.CountOpenCreatedBy(request.UserId) >= MaxOpenPerUser)
            throw new ConflictException($"Je hebt al {MaxOpenPerUser} open wensen.");

        var wish = new ProductWish { Name = name, Note = note, CreatedById = request.UserId };
        await wishes.Add(wish);

        var isAdmin = await ProductWishAccess.IsAdmin(roleProvider, request.UserId);
        var created = await ProductWishAccess.GetExisting(wishes, wish.Id, request.UserId);
        return created.ToDto(request.UserId, isAdmin);
    }
}

internal sealed class ToggleProductWishVoteHandler(IProductWishRepository wishes, IUserRoleProvider roleProvider)
    : IRequestHandler<ToggleProductWishVoteCommand, ProductWishDto>
{
    public async ValueTask<ProductWishDto> Handle(ToggleProductWishVoteCommand request, CancellationToken cancellationToken)
    {
        var existing = await ProductWishAccess.GetExisting(wishes, request.Id, request.UserId);
        if (existing.Wish.Status != ProductWishStatus.Open)
            throw new ConflictException("Op deze wens kun je niet meer stemmen.");

        await wishes.ToggleVote(request.Id, request.UserId);

        var isAdmin = await ProductWishAccess.IsAdmin(roleProvider, request.UserId);
        var updated = await ProductWishAccess.GetExisting(wishes, request.Id, request.UserId);
        return updated.ToDto(request.UserId, isAdmin);
    }
}

internal sealed class DeleteProductWishHandler(IProductWishRepository wishes, IUserRoleProvider roleProvider, IAuditLog auditLog)
    : IRequestHandler<DeleteProductWishCommand>
{
    public async ValueTask<Unit> Handle(DeleteProductWishCommand request, CancellationToken cancellationToken)
    {
        var existing = await ProductWishAccess.GetExisting(wishes, request.Id, request.UserId);
        var isAdmin = await ProductWishAccess.IsAdmin(roleProvider, request.UserId);
        var own = existing.Wish.CreatedById == request.UserId && existing.Wish.Status == ProductWishStatus.Open;
        if (!own && !isAdmin)
            throw new UnauthorizedAccessException("Only the creator of an open wish or an admin can delete it.");

        await wishes.Delete(request.Id);

        if (!own)
        {
            await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductWishDeleted, nameof(ProductWish),
                existing.Wish.Id.ToString(), existing.Wish.Name)
            {
                Before = new { existing.Wish.Name, existing.VoteCount },
            }, cancellationToken);
        }
        return Unit.Value;
    }
}

internal sealed class SetProductWishStatusHandler(
    IProductWishRepository wishes,
    IUserRoleProvider roleProvider,
    IUserNotifier notifier,
    IAuditLog auditLog,
    TimeProvider timeProvider) : IRequestHandler<SetProductWishStatusCommand, ProductWishDto>
{
    public async ValueTask<ProductWishDto> Handle(SetProductWishStatusCommand request, CancellationToken cancellationToken)
    {
        var status = ProductWishMappings.Parse(request.Status, allowAll: false)!.Value;
        if (!await ProductWishAccess.IsAdmin(roleProvider, request.UserId))
            throw new UnauthorizedAccessException("Only admins can change the status of a wish.");

        var existing = await ProductWishAccess.GetExisting(wishes, request.Id, request.UserId);
        if (existing.Wish.Status != status)
        {
            await wishes.SetStatus(request.Id, status, timeProvider.GetUtcNow().UtcDateTime);
            await auditLog.RecordAsync(new AuditRecord(AuditActions.ProductWishStatusChanged, nameof(ProductWish),
                existing.Wish.Id.ToString(), existing.Wish.Name)
            {
                Before = new { Status = ProductWishMappings.ToText(existing.Wish.Status) },
                After = new { Status = ProductWishMappings.ToText(status), existing.VoteCount },
            }, cancellationToken);
            await NotifyAsync(existing.Wish, status);
        }

        var updated = await ProductWishAccess.GetExisting(wishes, request.Id, request.UserId);
        return updated.ToDto(request.UserId, isAdmin: true);
    }

    private async Task NotifyAsync(ProductWish wish, ProductWishStatus status)
    {
        switch (status)
        {
            case ProductWishStatus.Added:
                // Good news for everyone who wanted it.
                await notifier.NotifyManyAsync(await wishes.GetInterestedUserIds(wish.Id),
                    "Je productwens is er!", $"\"{wish.Name}\" ligt nu in de bar.", ProductWishAccess.LinkUri, sendPush: true);
                break;
            case ProductWishStatus.Declined:
                await notifier.NotifyAsync(wish.CreatedById,
                    "Productwens afgewezen", $"\"{wish.Name}\" komt er (voorlopig) niet.", ProductWishAccess.LinkUri);
                break;
        }
    }
}
