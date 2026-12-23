using System.Security.Cryptography;
using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Invites;

internal static class InviteLinkMappings
{
    public static InviteLinkDto ToDto(this InviteLink link, DateTime nowUtc) => new()
    {
        Id = link.Id,
        Code = link.Code,
        Note = link.Note,
        CreatedOn = link.CreatedOn,
        ExpiresOn = link.ExpiresOn,
        MaxUses = link.MaxUses,
        UseCount = link.UseCount,
        RevokedOn = link.RevokedOn,
        CreatedByName = link.CreatedByName,
        IsActive = link.IsUsable(nowUtc),
    };

    /// <summary>A code that can't be guessed: 24 random bytes, URL-safe base64 (32 characters).</summary>
    public static string NewCode() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_');

    /// <summary>Codes are URL-safe base64 of a fixed length; anything else is not looked up.</summary>
    public static bool LooksLikeCode(string? code) =>
        code is { Length: InviteLink.CodeLength } && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}

internal sealed class GetInviteLinksHandler(IInviteLinkRepository links, TimeProvider time)
    : IRequestHandler<GetInviteLinksQuery, IList<InviteLinkDto>>
{
    internal const int MaxListed = 50;

    public async ValueTask<IList<InviteLinkDto>> Handle(GetInviteLinksQuery request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return (await links.GetRecent(MaxListed)).Select(l => l.ToDto(now)).ToList();
    }
}

internal sealed class CreateInviteLinkHandler(
    IInviteLinkRepository links,
    IApplicationUserRepository users,
    IAuditLog auditLog,
    TimeProvider time) : IRequestHandler<CreateInviteLinkCommand, InviteLinkDto>
{
    public async ValueTask<InviteLinkDto> Handle(CreateInviteLinkCommand request, CancellationToken cancellationToken)
    {
        if (request.ValidDays is < 1 or > InviteLink.MaxValidDays)
            throw new ArgumentException($"Een uitnodigingslink werkt 1 tot {InviteLink.MaxValidDays} dagen.");
        if (request.MaxUses is < 1 or > InviteLink.MaxUsesLimit)
            throw new ArgumentException($"Het maximum aantal accounts ligt tussen 1 en {InviteLink.MaxUsesLimit}.");
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note?.Length > InviteLink.MaxNoteLength)
            throw new ArgumentException($"De omschrijving mag hoogstens {InviteLink.MaxNoteLength} tekens zijn.");

        var actor = await users.GetById(request.ActorId);
        var now = time.GetUtcNow().UtcDateTime;
        var link = new InviteLink
        {
            Code = InviteLinkMappings.NewCode(),
            Note = note,
            CreatedOn = now,
            ExpiresOn = now.AddDays(request.ValidDays),
            MaxUses = request.MaxUses,
            CreatedById = request.ActorId,
            CreatedByName = actor.FullName,
        };
        await links.Add(link);

        await auditLog.RecordAsync(new AuditRecord(AuditActions.UserInviteCreated, nameof(InviteLink), link.Id.ToString(), note)
        {
            After = new { link.ExpiresOn, link.MaxUses, link.Note },
        }, cancellationToken);
        return link.ToDto(now);
    }
}

internal sealed class RevokeInviteLinkHandler(IInviteLinkRepository links, IAuditLog auditLog, TimeProvider time)
    : IRequestHandler<RevokeInviteLinkCommand>
{
    public async ValueTask<Unit> Handle(RevokeInviteLinkCommand request, CancellationToken cancellationToken)
    {
        if (!await links.Revoke(request.Id, time.GetUtcNow().UtcDateTime))
            throw new NotFoundException("Uitnodigingslink niet gevonden");

        await auditLog.RecordAsync(new AuditRecord(AuditActions.UserInviteRevoked, nameof(InviteLink), request.Id.ToString()),
            cancellationToken);
        return Unit.Value;
    }
}

internal sealed class CheckInviteLinkHandler(IInviteLinkRepository links, TimeProvider time)
    : IRequestHandler<CheckInviteLinkQuery, InviteLinkCheckDto>
{
    public async ValueTask<InviteLinkCheckDto> Handle(CheckInviteLinkQuery request, CancellationToken cancellationToken)
    {
        if (!InviteLinkMappings.LooksLikeCode(request.Code)) return new InviteLinkCheckDto();
        var link = await links.GetByCode(request.Code);
        var now = time.GetUtcNow().UtcDateTime;
        return link != null && link.IsUsable(now)
            ? new InviteLinkCheckDto { Valid = true, ExpiresOn = link.ExpiresOn }
            : new InviteLinkCheckDto();
    }
}

internal sealed class UseInviteLinkHandler(IInviteLinkRepository links, IAuditLog auditLog, TimeProvider time)
    : IRequestHandler<UseInviteLinkCommand, bool>
{
    public async ValueTask<bool> Handle(UseInviteLinkCommand request, CancellationToken cancellationToken)
    {
        if (!InviteLinkMappings.LooksLikeCode(request.Code)) return false;
        if (!await links.TryUse(request.Code, time.GetUtcNow().UtcDateTime)) return false;

        var link = await links.GetByCode(request.Code);
        await auditLog.RecordAsync(new AuditRecord(AuditActions.UserJoinedByInvite, nameof(InviteLink), link?.Id.ToString(), link?.Note)
        {
            TargetUserId = request.UserId,
            TargetUserName = request.UserName,
        }, cancellationToken);
        return true;
    }
}
