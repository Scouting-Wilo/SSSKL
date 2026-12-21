using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.EventPolls.Commands.AnswerEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.CloseEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.CreateEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.DeleteEventPoll;
using SSSKL.Application.Features.EventPolls.Commands.UpdateEventPoll;
using SSSKL.Application.Features.EventPolls.Queries.GetEventPollById;
using SSSKL.Application.Features.EventPolls.Queries.GetEventPolls;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Constants;
using SSSKL.Web.Registrations;



/// <summary>Date polls for planning events: members (User/Admin) only.</summary>
[Authorize(Roles = "User,Admin")]
[FeatureGate(AppFeatures.EventPolls)]
[Route("v1/[controller]")]
[ApiController]
public class EventPollsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginationObject<EventPollDto>>> GetAll([FromQuery] int skip = 0, [FromQuery] int take = 15)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        return Ok(await sender.Send(new GetEventPollsQuery(userId, skip, take)));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EventPollDto>> GetById(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        return Ok(await sender.Send(new GetEventPollByIdQuery(id, userId)));
    }

    [HttpPost]
    public async Task<ActionResult<EventPollDto>> Create([FromBody] EventPollCreateDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        var created = await sender.Send(new CreateEventPollCommand(dto, userId));
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<EventPollDto>> Update(Guid id, [FromBody] EventPollCreateDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        return Ok(await sender.Send(new UpdateEventPollCommand(id, dto, userId)));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        await sender.Send(new DeleteEventPollCommand(id, userId));
        return NoContent();
    }

    /// <summary>Sets the caller's Ja/Misschien/Nee for one option; returns the poll as it is now.</summary>
    [HttpPut("{id:guid}/options/{optionId:guid}/answer")]
    public async Task<ActionResult<EventPollDto>> Answer(Guid id, Guid optionId, [FromBody] EventPollVoteDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        return Ok(await sender.Send(new AnswerEventPollCommand(id, optionId, userId, dto.Answer)));
    }

    /// <summary>Closes the poll on the picked option; the event can then be created with <c>PollId</c>.</summary>
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<EventPollDto>> Close(Guid id, [FromBody] EventPollCloseDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        return Ok(await sender.Send(new CloseEventPollCommand(id, dto.OptionId, userId)));
    }
}
