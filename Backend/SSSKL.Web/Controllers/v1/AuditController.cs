using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Audit.Queries.GetAuditEntries;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

[Authorize(Roles = "Admin")]
[Route("v1/[controller]")]
[ApiController]
public class AuditController(ISender sender) : ControllerBase
{
    // GET v1/audit?category=TopUp&userId=...&from=2026-12-01&to=2026-12-08&skip=0&take=25
    [HttpGet]
    public async Task<ActionResult<PaginationObject<AuditEntryDto>>> Get(
        [FromQuery] string? category,
        [FromQuery] string? userId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 25)
    {
        return Ok(await sender.Send(new GetAuditEntriesQuery(category, userId, from, to, skip, take)));
    }
}
