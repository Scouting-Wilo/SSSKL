using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Search.Queries.Search;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>The site search (SPA header dialog, the app's Meer tab).</summary>
[Authorize(Roles = "User,Admin")]
[Route("v1/[controller]")]
[ApiController]
public class SearchController(ISender sender) : ControllerBase
{
    // GET v1/search?q=...&take=5
    /// <summary>
    /// Members, events, quotes and products matching <paramref name="q"/> (case-insensitive, at least 2 characters;
    /// shorter gives empty groups), at most <paramref name="take"/> (1-10) per group, only what the user may see.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<SearchResultsDto>> Search([FromQuery] string? q, [FromQuery] int take = 5, CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null) return Unauthorized();

        return Ok(await sender.Send(new SearchQuery(q, take, userId), cancellationToken));
    }
}
