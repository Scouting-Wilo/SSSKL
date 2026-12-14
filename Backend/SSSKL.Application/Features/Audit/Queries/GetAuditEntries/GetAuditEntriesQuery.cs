using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Audit.Queries.GetAuditEntries;

/// <summary>Audit log entries for admins, newest first. See <c>AuditFilter</c> for the filters.</summary>
public sealed record GetAuditEntriesQuery(
    string? Category,
    string? UserId,
    DateTime? From,
    DateTime? To,
    int Skip,
    int Take) : IRequest<PaginationObject<AuditEntryDto>>;
