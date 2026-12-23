using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Invites;

/// <summary>The newest invite links, for the admin page.</summary>
public sealed record GetInviteLinksQuery : IRequest<IList<InviteLinkDto>>;

/// <summary>An admin makes a link that is valid for a number of days, optionally for a number of accounts.</summary>
public sealed record CreateInviteLinkCommand(string ActorId, int ValidDays, int? MaxUses, string? Note) : IRequest<InviteLinkDto>;

/// <summary>An admin switches a link off before it expires.</summary>
public sealed record RevokeInviteLinkCommand(Guid Id) : IRequest;

/// <summary>Whether a link still works, for the registration page (anonymous).</summary>
public sealed record CheckInviteLinkQuery(string Code) : IRequest<InviteLinkCheckDto>;

/// <summary>
/// Counts one use of the link for a new account. True when it still worked: the caller then gives the account
/// the User role. Records <c>User.JoinedByInvite</c> in the audit log.
/// </summary>
public sealed record UseInviteLinkCommand(string Code, string UserId, string UserName) : IRequest<bool>;
