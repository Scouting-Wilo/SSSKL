using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.TopUps.Commands.ChargeMembers;
using SSSKL.Application.Features.TopUps.Commands.CreateTopUp;
using SSSKL.Application.Features.TopUps.Commands.DeleteTopUp;
using SSSKL.Application.Features.TopUps.Queries.GetPersonalTopUps;
using SSSKL.Application.Features.TopUps.Queries.GetTopUpInstructions;
using SSSKL.Application.Features.TopUps.Queries.GetTopUpById;
using SSSKL.Application.Features.TopUps.Queries.GetTopUps;
using SSSKL.Application.Features.TopUps.Queries.PreviewMemberCharge;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

[Authorize]
[Route("v1/[controller]")]
[ApiController]
public class TopUpController(ISender sender) : ControllerBase
{
    // GET v1/topup
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<ActionResult<PaginationObject<TopUpDto>>> GetAll([FromQuery] int skip = 0, [FromQuery] int take = 15)
    {
        var username = User.Identity!.Name; // non-nullable per auth
        if (string.IsNullOrWhiteSpace(username)) return Unauthorized();

        return Ok(await sender.Send(new GetTopUpsQuery(skip, take)));
    }

    // GET v1/topup/personal
    [Authorize]
    [HttpGet("personal")]
    public async Task<ActionResult<PaginationObject<TopUpDto>>> GetPersonal([FromQuery] int skip = 0, [FromQuery] int take = 15)
    {
        var username = User.Identity!.Name; // non-nullable per auth
        if (string.IsNullOrWhiteSpace(username)) return Unauthorized();

        return Ok(await sender.Send(new GetPersonalTopUpsQuery(username, skip, take)));
    }

    // GET v1/topup/instructions - "Zo waardeer je op" on Mijn saldo
    [Authorize]
    [HttpGet("instructions")]
    public async Task<ActionResult<TopUpInstructionsDto>> GetInstructions()
        => Ok(await sender.Send(new GetTopUpInstructionsQuery(), HttpContext.RequestAborted));

    // GET v1/topup/{id}
    [Authorize(Roles = "Admin")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TopUpDto>> GetById(Guid id)
    {
        return Ok(await sender.Send(new GetTopUpByIdQuery(id)));
    }

    // POST v1/topup
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<TopUpDto>> Create([FromBody] TopUpCreateDto? dto)
    {
        if (dto == null) return BadRequest();

        if (ModelState.Values.SelectMany(v => v.Errors).Any())
        {
            return BadRequest(ModelState);
        }

        var topUp = await sender.Send(new CreateTopUpCommand(dto.UserName, dto.Saldo, dto.Description));
        return CreatedAtAction(nameof(GetById), new { id = topUp.Id }, topUp);
    }

    // POST v1/topup/charge/preview: who would be charged and who goes below the minimum saldo; changes nothing
    [Authorize(Roles = "Admin")]
    [HttpPost("charge/preview")]
    public async Task<ActionResult<MemberChargePreviewDto>> PreviewCharge([FromBody] MemberChargeDto? dto)
    {
        if (dto == null) return BadRequest();
        return Ok(await sender.Send(new PreviewMemberChargeQuery(dto)));
    }

    // POST v1/topup/charge: charges an amount to many members at once (negative top-ups with a description)
    [Authorize(Roles = "Admin")]
    [HttpPost("charge")]
    public async Task<ActionResult<MemberChargeResultDto>> Charge([FromBody] MemberChargeDto? dto)
    {
        if (dto == null) return BadRequest();
        return Ok(await sender.Send(new ChargeMembersCommand(dto)));
    }

    // DELETE v1/topup/{id}
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await sender.Send(new DeleteTopUpCommand(id));
        return NoContent();
    }
}
