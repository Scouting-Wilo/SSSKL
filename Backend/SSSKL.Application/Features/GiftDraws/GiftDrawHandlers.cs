using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.GiftDraws;

internal static class GiftDrawAccess
{
    public static string LinkUri(Guid id) => $"/lootjes/{id}";

    public static async Task<bool> IsAdmin(IUserRoleProvider roleProvider, string userId) =>
        (await roleProvider.GetRoles(userId)).Contains(Roles.Admin);

    public static async Task<GiftDrawWithParticipants> GetExisting(IGiftDrawRepository draws, Guid id) =>
        await draws.GetById(id) ?? throw new NotFoundException("Gift draw not found");

    /// <summary>The organiser or an admin; throws otherwise.</summary>
    public static async Task<bool> EnsureCanManage(IUserRoleProvider roleProvider, GiftDraw draw, string userId)
    {
        var isAdmin = await IsAdmin(roleProvider, userId);
        if (!isAdmin && draw.CreatedById != userId)
            throw new UnauthorizedAccessException("Only the organiser or an admin can change this draw.");
        return isAdmin;
    }

    public static async Task<GiftDrawDto> Reload(IGiftDrawRepository draws, IUserRoleProvider roleProvider, Guid id, string userId) =>
        (await GetExisting(draws, id)).ToDto(userId, await IsAdmin(roleProvider, userId));

    /// <summary>Trims and checks the fields of a new or edited draw.</summary>
    public static (string Name, string? Description, decimal? Budget) Validate(string? name, string? description, decimal? budget)
    {
        var trimmedName = name?.Trim() ?? "";
        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedName.Length == 0)
            throw new ArgumentException("Geef de trekking een naam.");
        if (trimmedName.Length > GiftDraw.MaxNameLength)
            throw new ArgumentException($"Houd de naam kort: hooguit {GiftDraw.MaxNameLength} tekens.");
        if (trimmedDescription?.Length > GiftDraw.MaxDescriptionLength)
            throw new ArgumentException($"De toelichting mag hooguit {GiftDraw.MaxDescriptionLength} tekens zijn.");
        if (budget is { } b && (b <= 0 || b > GiftDraw.MaxBudget || decimal.Round(b, 2) != b))
            throw new ArgumentException($"Het budget moet tussen € 0,01 en € {GiftDraw.MaxBudget:0} liggen, met hooguit twee decimalen.");
        return (trimmedName, trimmedDescription, budget);
    }
}

internal sealed class GetGiftDrawsHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider)
    : IRequestHandler<GetGiftDrawsQuery, IList<GiftDrawDto>>
{
    /// <summary>Plenty for a club: a few draws a year.</summary>
    public const int MaxItems = 50;

    public async ValueTask<IList<GiftDrawDto>> Handle(GetGiftDrawsQuery request, CancellationToken cancellationToken)
    {
        var isAdmin = await GiftDrawAccess.IsAdmin(roleProvider, request.UserId);
        var items = await draws.GetAll(MaxItems);
        return items.Select(i => i.ToDto(request.UserId, isAdmin)).ToList();
    }
}

internal sealed class GetGiftDrawHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider)
    : IRequestHandler<GetGiftDrawQuery, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(GetGiftDrawQuery request, CancellationToken cancellationToken) =>
        await GiftDrawAccess.Reload(draws, roleProvider, request.Id, request.UserId);
}

internal sealed class GetGiftDrawMembersHandler(IApplicationUserRepository users)
    : IRequestHandler<GetGiftDrawMembersQuery, IList<GiftDrawMemberDto>>
{
    public async ValueTask<IList<GiftDrawMemberDto>> Handle(GetGiftDrawMembersQuery request, CancellationToken cancellationToken)
    {
        var ids = await users.GetConsumerIds();
        if (ids.Count == 0) return [];
        return (await users.GetByIds(ids))
            .Select(u => u.ToMember())
            .OrderBy(u => u.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}

internal sealed class CreateGiftDrawHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider)
    : IRequestHandler<CreateGiftDrawCommand, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(CreateGiftDrawCommand request, CancellationToken cancellationToken)
    {
        var (name, description, budget) = GiftDrawAccess.Validate(request.Name, request.Description, request.Budget);
        var draw = new GiftDraw
        {
            Name = name,
            Description = description,
            Budget = budget,
            ExchangeOn = request.ExchangeOn,
            CreatedById = request.UserId,
        };
        await draws.Add(draw, request.Join);
        return await GiftDrawAccess.Reload(draws, roleProvider, draw.Id, request.UserId);
    }
}

internal sealed class UpdateGiftDrawHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider)
    : IRequestHandler<UpdateGiftDrawCommand, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(UpdateGiftDrawCommand request, CancellationToken cancellationToken)
    {
        var existing = await GiftDrawAccess.GetExisting(draws, request.Id);
        await GiftDrawAccess.EnsureCanManage(roleProvider, existing.Draw, request.UserId);
        var (name, description, budget) = GiftDrawAccess.Validate(request.Name, request.Description, request.Budget);
        await draws.Update(request.Id, name, description, budget, request.ExchangeOn);
        return await GiftDrawAccess.Reload(draws, roleProvider, request.Id, request.UserId);
    }
}

internal sealed class DeleteGiftDrawHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider)
    : IRequestHandler<DeleteGiftDrawCommand>
{
    public async ValueTask<Unit> Handle(DeleteGiftDrawCommand request, CancellationToken cancellationToken)
    {
        var existing = await GiftDrawAccess.GetExisting(draws, request.Id);
        await GiftDrawAccess.EnsureCanManage(roleProvider, existing.Draw, request.UserId);
        await draws.Delete(request.Id);
        return Unit.Value;
    }
}

internal sealed class JoinGiftDrawHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider, IApplicationUserRepository users)
    : IRequestHandler<JoinGiftDrawCommand, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(JoinGiftDrawCommand request, CancellationToken cancellationToken)
    {
        var existing = await GiftDrawAccess.GetExisting(draws, request.Id);
        if (request.ParticipantId != request.UserId)
            await GiftDrawAccess.EnsureCanManage(roleProvider, existing.Draw, request.UserId);
        if (existing.Draw.DrawnOn != null)
            throw new ConflictException("Er is al geloot. Vraag de organisator om de trekking terug te draaien.");
        if (existing.Participants.Count >= GiftDraw.MaxParticipants)
            throw new ConflictException($"Er doen al {GiftDraw.MaxParticipants} leden mee.");
        if (!(await users.GetConsumerIds()).Contains(request.ParticipantId))
            throw new ArgumentException("Alleen leden die bestellen kunnen meedoen.");

        await draws.AddParticipant(request.Id, request.ParticipantId);
        return await GiftDrawAccess.Reload(draws, roleProvider, request.Id, request.UserId);
    }
}

internal sealed class LeaveGiftDrawHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider)
    : IRequestHandler<LeaveGiftDrawCommand, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(LeaveGiftDrawCommand request, CancellationToken cancellationToken)
    {
        var existing = await GiftDrawAccess.GetExisting(draws, request.Id);
        if (request.ParticipantId != request.UserId)
            await GiftDrawAccess.EnsureCanManage(roleProvider, existing.Draw, request.UserId);
        if (existing.Draw.DrawnOn != null)
            throw new ConflictException("Er is al geloot. Vraag de organisator om de trekking terug te draaien.");

        await draws.RemoveParticipant(request.Id, request.ParticipantId);
        return await GiftDrawAccess.Reload(draws, roleProvider, request.Id, request.UserId);
    }
}

internal sealed class SetGiftDrawWishlistHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider)
    : IRequestHandler<SetGiftDrawWishlistCommand, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(SetGiftDrawWishlistCommand request, CancellationToken cancellationToken)
    {
        var existing = await GiftDrawAccess.GetExisting(draws, request.Id);
        if (existing.Participants.All(p => p.UserId != request.UserId))
            throw new ConflictException("Doe eerst mee om een verlanglijstje in te vullen.");
        var wishlist = string.IsNullOrWhiteSpace(request.Wishlist) ? null : request.Wishlist.Trim();
        if (wishlist?.Length > GiftDrawParticipant.MaxWishlistLength)
            throw new ArgumentException($"Je verlanglijstje mag hooguit {GiftDrawParticipant.MaxWishlistLength} tekens zijn.");

        await draws.SetWishlist(request.Id, request.UserId, wishlist);
        return await GiftDrawAccess.Reload(draws, roleProvider, request.Id, request.UserId);
    }
}

internal sealed class DrawGiftDrawHandler(
    IGiftDrawRepository draws,
    IUserRoleProvider roleProvider,
    IApplicationUserRepository users,
    IUserNotifier notifier,
    TimeProvider timeProvider) : IRequestHandler<DrawGiftDrawCommand, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(DrawGiftDrawCommand request, CancellationToken cancellationToken)
    {
        var existing = await GiftDrawAccess.GetExisting(draws, request.Id);
        await GiftDrawAccess.EnsureCanManage(roleProvider, existing.Draw, request.UserId);
        if (existing.Draw.DrawnOn != null)
            throw new ConflictException("Er is al geloot.");

        // Members archived since they joined can't buy a present any more.
        var consumers = (await users.GetConsumerIds()).ToHashSet();
        foreach (var gone in existing.Participants.Where(p => !consumers.Contains(p.UserId)).ToList())
        {
            await draws.RemoveParticipant(request.Id, gone.UserId);
            existing.Participants.Remove(gone);
        }
        if (existing.Participants.Count < GiftDraw.MinParticipants)
            throw new ConflictException($"Er zijn minstens {GiftDraw.MinParticipants} deelnemers nodig om te loten.");

        var recipients = GiftDrawAssigner.Assign(existing.Participants.Select(p => p.UserId));
        if (!await draws.SaveDraw(request.Id, recipients, timeProvider.GetUtcNow().UtcDateTime))
            throw new ConflictException("Er deed net iemand mee of stopte, of er is al geloot. Laad de pagina opnieuw.");

        await notifier.NotifyManyAsync(recipients.Keys, "Je hebt een lootje!",
            $"Er is geloot voor \"{existing.Draw.Name}\". Kijk wie jij hebt getrokken.",
            GiftDrawAccess.LinkUri(request.Id), sendPush: true);
        return await GiftDrawAccess.Reload(draws, roleProvider, request.Id, request.UserId);
    }
}

internal sealed class ResetGiftDrawHandler(IGiftDrawRepository draws, IUserRoleProvider roleProvider, IUserNotifier notifier)
    : IRequestHandler<ResetGiftDrawCommand, GiftDrawDto>
{
    public async ValueTask<GiftDrawDto> Handle(ResetGiftDrawCommand request, CancellationToken cancellationToken)
    {
        var existing = await GiftDrawAccess.GetExisting(draws, request.Id);
        await GiftDrawAccess.EnsureCanManage(roleProvider, existing.Draw, request.UserId);
        if (existing.Draw.DrawnOn == null)
            throw new ConflictException("Er is nog niet geloot.");

        await draws.ResetDraw(request.Id);
        await notifier.NotifyManyAsync(existing.Participants.Select(p => p.UserId), "Trekking teruggedraaid",
            $"Je lootje voor \"{existing.Draw.Name}\" telt niet meer. Na de nieuwe trekking krijg je een ander.",
            GiftDrawAccess.LinkUri(request.Id), sendPush: true);
        return await GiftDrawAccess.Reload(draws, roleProvider, request.Id, request.UserId);
    }
}
