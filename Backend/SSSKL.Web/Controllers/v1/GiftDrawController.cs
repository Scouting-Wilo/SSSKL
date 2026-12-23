using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.GiftDraws;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Constants;
using SSSKL.Web.Registrations;

namespace SSSKL.Web.Controllers.v1;

/// <summary>Lootjes trekken: members join a draw, the organiser draws, each participant only sees their own lot.</summary>
[Authorize(Roles = "User,Admin,Reviewer")]
[FeatureGate(AppFeatures.GiftDraws)]
[Route("v1/[controller]")]
[ApiController]
public class GiftDrawController(ISender sender) : ControllerBase
{
    // GET v1/giftdraw
    [HttpGet]
    public async Task<ActionResult<IList<GiftDrawDto>>> GetAll() =>
        Ok(await sender.Send(new GetGiftDrawsQuery(GetUserId())));

    // GET v1/giftdraw/members
    [HttpGet("members")]
    public async Task<ActionResult<IList<GiftDrawMemberDto>>> GetMembers() =>
        Ok(await sender.Send(new GetGiftDrawMembersQuery()));

    // GET v1/giftdraw/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GiftDrawDto>> Get(Guid id) =>
        Ok(await sender.Send(new GetGiftDrawQuery(id, GetUserId())));

    // POST v1/giftdraw
    [Authorize(Roles = "User,Admin")]
    [HttpPost]
    public async Task<ActionResult<GiftDrawDto>> Create([FromBody] GiftDrawCreateDto dto)
    {
        var created = await sender.Send(new CreateGiftDrawCommand(GetUserId(), dto.Name, dto.Description, dto.Budget,
            dto.ExchangeOn, dto.Join));
        return Created($"/api/v1/giftdraw/{created.Id}", created);
    }

    // PUT v1/giftdraw/{id}
    [Authorize(Roles = "User,Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GiftDrawDto>> Update(Guid id, [FromBody] GiftDrawUpdateDto dto) =>
        Ok(await sender.Send(new UpdateGiftDrawCommand(id, GetUserId(), dto.Name, dto.Description, dto.Budget, dto.ExchangeOn)));

    // DELETE v1/giftdraw/{id}
    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await sender.Send(new DeleteGiftDrawCommand(id, GetUserId()));
        return NoContent();
    }

    // POST v1/giftdraw/{id}/join
    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/join")]
    public async Task<ActionResult<GiftDrawDto>> Join(Guid id)
    {
        var userId = GetUserId();
        return Ok(await sender.Send(new JoinGiftDrawCommand(id, userId, userId)));
    }

    // DELETE v1/giftdraw/{id}/join
    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}/join")]
    public async Task<ActionResult<GiftDrawDto>> Leave(Guid id)
    {
        var userId = GetUserId();
        return Ok(await sender.Send(new LeaveGiftDrawCommand(id, userId, userId)));
    }

    // POST v1/giftdraw/{id}/participants
    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/participants")]
    public async Task<ActionResult<GiftDrawDto>> AddParticipant(Guid id, [FromBody] GiftDrawParticipantAddDto dto) =>
        Ok(await sender.Send(new JoinGiftDrawCommand(id, GetUserId(), dto.UserId)));

    // DELETE v1/giftdraw/{id}/participants/{userId}
    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}/participants/{userId}")]
    public async Task<ActionResult<GiftDrawDto>> RemoveParticipant(Guid id, string userId) =>
        Ok(await sender.Send(new LeaveGiftDrawCommand(id, GetUserId(), userId)));

    // PUT v1/giftdraw/{id}/wishlist
    [Authorize(Roles = "User,Admin")]
    [HttpPut("{id:guid}/wishlist")]
    public async Task<ActionResult<GiftDrawDto>> SetWishlist(Guid id, [FromBody] GiftDrawWishlistDto dto) =>
        Ok(await sender.Send(new SetGiftDrawWishlistCommand(id, GetUserId(), dto.Wishlist)));

    // POST v1/giftdraw/{id}/draw
    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/draw")]
    public async Task<ActionResult<GiftDrawDto>> Draw(Guid id) =>
        Ok(await sender.Send(new DrawGiftDrawCommand(id, GetUserId())));

    // DELETE v1/giftdraw/{id}/draw
    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}/draw")]
    public async Task<ActionResult<GiftDrawDto>> Reset(Guid id) =>
        Ok(await sender.Send(new ResetGiftDrawCommand(id, GetUserId())));

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")
        ?? throw new UnauthorizedAccessException();
}
