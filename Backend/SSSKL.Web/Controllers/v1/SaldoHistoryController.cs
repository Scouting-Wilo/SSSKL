using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.SaldoHistory.Queries.GetSaldoHistory;
using SSSKL.Contracts.Dto.Api.v1;
using System.Security.Claims;

namespace SSSKL.Web.Controllers.v1;

/// <summary>Everything that changed your saldo in one list: orders, top-ups and charges, and saldo transfers.</summary>
// Every signed-in account has a saldo; pending guests are held back by the membership filter.
[Authorize]
[Route("v1/[controller]")]
[ApiController]
public class SaldoHistoryController(ISender sender) : ControllerBase
{
    // GET v1/saldohistory?skip=0&take=20&filter=all|orders|topups|transfers - newest first, with the balance after
    // each change (only without a filter)
    [HttpGet]
    public async Task<ActionResult<SaldoHistoryDto>> Get(
        [FromQuery] int skip = 0, [FromQuery] int take = 20, [FromQuery] string? filter = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetSaldoHistoryQuery(userId, skip, take, filter)));
    }
}
