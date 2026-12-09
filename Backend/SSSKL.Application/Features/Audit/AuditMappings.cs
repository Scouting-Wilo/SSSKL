using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Audit;

internal static class AuditMappings
{
    public static AuditEntryDto ToDto(this AuditEntry entry) => new()
    {
        Id = entry.Id,
        CreatedOn = entry.CreatedOn,
        ActorId = entry.ActorId,
        ActorName = entry.ActorName,
        Action = entry.Action,
        Category = AuditActions.CategoryOf(entry.Action),
        TargetType = entry.TargetType,
        TargetId = entry.TargetId,
        TargetName = entry.TargetName,
        TargetUserId = entry.TargetUserId,
        TargetUserName = entry.TargetUserName,
        Amount = entry.Amount,
        Before = entry.Before,
        After = entry.After
    };
}
