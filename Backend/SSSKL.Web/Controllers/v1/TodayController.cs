using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Birthdays;
using SSSKL.Application.Features.Today.Queries.GetToday;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>
/// The "Vandaag" strip on the POS (website) and the Kassa (app): today's events with your RSVP and the date polls
/// you haven't answered. Members and admins only, like date polls; kiosks are shared and don't show it.
/// </summary>
[Authorize(Roles = "User,Admin")]
[Route("v1/[controller]")]
[ApiController]
public class TodayController(ISender sender) : ControllerBase
{
    // GET v1/today
    [HttpGet]
    public async Task<ActionResult<TodayDto>> Get()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetTodayQuery(userId)));
    }

    // GET v1/today/birthdays - first names of today's birthdays, for the live display (which runs signed out)
    [AllowAnonymous]
    [HttpGet("birthdays")]
    public async Task<ActionResult<IList<BirthdayGreetingDto>>> GetBirthdays() =>
        Ok(await sender.Send(new GetBirthdayGreetingsQuery()));
}
