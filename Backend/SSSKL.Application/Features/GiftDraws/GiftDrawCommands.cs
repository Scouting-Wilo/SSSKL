using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.GiftDraws;

/// <summary>The newest draws, each as <paramref name="UserId"/> sees it.</summary>
public sealed record GetGiftDrawsQuery(string UserId) : IRequest<IList<GiftDrawDto>>;

public sealed record GetGiftDrawQuery(Guid Id, string UserId) : IRequest<GiftDrawDto>;

/// <summary>The members who can take part (everyone who orders), by name.</summary>
public sealed record GetGiftDrawMembersQuery : IRequest<IList<GiftDrawMemberDto>>;

public sealed record CreateGiftDrawCommand(string UserId, string Name, string? Description, decimal? Budget,
    DateOnly? ExchangeOn, bool Join) : IRequest<GiftDrawDto>;

/// <summary>The organiser or an admin changes the name, description, budget or day.</summary>
public sealed record UpdateGiftDrawCommand(Guid Id, string UserId, string Name, string? Description, decimal? Budget,
    DateOnly? ExchangeOn) : IRequest<GiftDrawDto>;

public sealed record DeleteGiftDrawCommand(Guid Id, string UserId) : IRequest;

/// <summary>
/// Adds <paramref name="ParticipantId"/> before the draw: the user themselves, or anyone when the user manages the draw.
/// </summary>
public sealed record JoinGiftDrawCommand(Guid Id, string UserId, string ParticipantId) : IRequest<GiftDrawDto>;

/// <summary>Removes <paramref name="ParticipantId"/> before the draw: the user themselves, or anyone when the user manages it.</summary>
public sealed record LeaveGiftDrawCommand(Guid Id, string UserId, string ParticipantId) : IRequest<GiftDrawDto>;

public sealed record SetGiftDrawWishlistCommand(Guid Id, string UserId, string? Wishlist) : IRequest<GiftDrawDto>;

/// <summary>The organiser or an admin draws the lots and every participant hears they have one.</summary>
public sealed record DrawGiftDrawCommand(Guid Id, string UserId) : IRequest<GiftDrawDto>;

/// <summary>The organiser or an admin undoes the draw, so members can join or leave before drawing again.</summary>
public sealed record ResetGiftDrawCommand(Guid Id, string UserId) : IRequest<GiftDrawDto>;
