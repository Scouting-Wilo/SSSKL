using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Audit.Queries.GetAuditEntries;

internal sealed class GetAuditEntriesHandler(IAuditRepository auditRepository)
    : IRequestHandler<GetAuditEntriesQuery, PaginationObject<AuditEntryDto>>
{
    public async ValueTask<PaginationObject<AuditEntryDto>> Handle(GetAuditEntriesQuery request, CancellationToken cancellationToken)
    {
        var category = string.IsNullOrWhiteSpace(request.Category) ? null : request.Category.Trim();
        if (category != null && !AuditActions.Categories.Contains(category, StringComparer.Ordinal))
            throw new ArgumentException($"Unknown audit category '{category}'.");
        if (request.From is { } from && request.To is { } to && from >= to)
            throw new ArgumentException("'from' must be before 'to'.");

        var filter = new AuditFilter(
            category,
            string.IsNullOrWhiteSpace(request.UserId) ? null : request.UserId,
            ToUtc(request.From),
            ToUtc(request.To));
        var skip = Math.Max(0, request.Skip);
        var take = request.Take is > 0 and <= 100 ? request.Take : 25;

        var items = await auditRepository.GetPaged(filter, skip, take);
        var total = await auditRepository.GetCount(filter);

        return new PaginationObject<AuditEntryDto>
        {
            Items = items.Select(e => e.ToDto()).ToList(),
            TotalCount = total
        };
    }

    private static DateTime? ToUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Unspecified } v => DateTime.SpecifyKind(v, DateTimeKind.Utc),
        { } v => v.ToUniversalTime()
    };
}
