using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.ProductWishes;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Constants;
using SSSKL.Web.Registrations;

namespace SSSKL.Web.Controllers.v1;

/// <summary>Product wishes: members suggest products and upvote them, admins see the ranking and handle them.</summary>
[Authorize(Roles = "User,Admin,Reviewer")]
[FeatureGate(AppFeatures.ProductWishes)]
[Route("v1/[controller]")]
[ApiController]
public class ProductWishController(ISender sender) : ControllerBase
{
    // GET v1/productwish?status=open|added|declined|all
    [HttpGet]
    public async Task<ActionResult<ProductWishListDto>> GetAll([FromQuery] string? status = null) =>
        Ok(await sender.Send(new GetProductWishesQuery(GetUserId(), status)));

    // POST v1/productwish
    [Authorize(Roles = "User,Admin")]
    [HttpPost]
    public async Task<ActionResult<ProductWishDto>> Create([FromBody] ProductWishCreateDto dto)
    {
        var created = await sender.Send(new CreateProductWishCommand(GetUserId(), dto.Name, dto.Note));
        return Created($"/api/v1/productwish/{created.Id}", created);
    }

    // POST v1/productwish/{id}/vote
    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/vote")]
    public async Task<ActionResult<ProductWishDto>> ToggleVote(Guid id) =>
        Ok(await sender.Send(new ToggleProductWishVoteCommand(id, GetUserId())));

    // DELETE v1/productwish/{id}
    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await sender.Send(new DeleteProductWishCommand(id, GetUserId()));
        return NoContent();
    }

    // PUT v1/productwish/{id}/status
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ProductWishDto>> SetStatus(Guid id, [FromBody] ProductWishStatusDto dto) =>
        Ok(await sender.Send(new SetProductWishStatusCommand(id, GetUserId(), dto.Status)));

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")
        ?? throw new UnauthorizedAccessException();
}
