using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Invites;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>
/// Invite links: accounts registered with one get the User role straight away, without an admin's approval.
/// Admins make and revoke them; the registration page checks one anonymously.
/// </summary>
[Authorize(Roles = "Admin")]
[Route("v1/[controller]")]
[ApiController]
public class InviteLinkController(ISender sender) : ControllerBase
{
    // GET v1/invitelink
    [HttpGet]
    public async Task<ActionResult<IList<InviteLinkDto>>> GetAll() =>
        Ok(await sender.Send(new GetInviteLinksQuery()));

    // POST v1/invitelink
    [HttpPost]
    public async Task<ActionResult<InviteLinkDto>> Create([FromBody] InviteLinkCreateDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
        var created = await sender.Send(new CreateInviteLinkCommand(userId, dto.ValidDays, dto.MaxUses, dto.Note));
        return Created($"/api/v1/invitelink/{created.Id}", created);
    }

    // DELETE v1/invitelink/{id} - switches the link off
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id)
    {
        await sender.Send(new RevokeInviteLinkCommand(id));
        return NoContent();
    }

    // GET v1/invitelink/check/{code} - whether the link still works (the registration page)
    [AllowAnonymous]
    [HttpGet("check/{code}")]
    public async Task<ActionResult<InviteLinkCheckDto>> Check(string code) =>
        Ok(await sender.Send(new CheckInviteLinkQuery(code)));
}
