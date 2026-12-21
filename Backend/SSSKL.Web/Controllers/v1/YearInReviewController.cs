using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.YearInReview.Queries.GetYearInReview;
using SSSKL.Application.Features.YearInReview.Queries.GetYearInReviewStatus;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>
/// The Jaaroverzicht: a member's year in numbers, open from the go-live day admins set (global setting
/// <c>YearInReviewLiveOn</c>) for 60 days; admins can always preview it. <c>me?year=</c> with the current year also
/// feeds the "Dit jaar" statistics, so it isn't behind a feature gate: switched off, the status says unavailable
/// and only the current year opens. Members and admins; kiosks are shared accounts.
/// </summary>
[Authorize(Roles = "User,Admin")]
[Route("v1/[controller]")]
[ApiController]
public class YearInReviewController(ISender sender) : ControllerBase
{
    // GET v1/yearinreview
    [HttpGet]
    public async Task<ActionResult<YearInReviewStatusDto>> GetStatus()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        return Ok(await sender.Send(new GetYearInReviewStatusQuery(userId)));
    }

    // GET v1/yearinreview/me?year=2026
    [HttpGet("me")]
    public async Task<ActionResult<YearInReviewDto>> GetMine([FromQuery] int? year = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        return Ok(await sender.Send(new GetYearInReviewQuery(userId, year)));
    }
}
