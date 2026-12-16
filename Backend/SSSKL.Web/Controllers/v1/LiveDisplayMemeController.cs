using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.LiveDisplay.Commands.AddLiveDisplayMeme;
using SSSKL.Application.Features.LiveDisplay.Commands.DeleteLiveDisplayMeme;
using SSSKL.Application.Features.LiveDisplay.Queries.GetLiveDisplayMemes;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>
/// The pictures the live display shows between the product leaderboards. Anyone can read them (the live display
/// runs without signing in, like the leaderboards); admins add and remove them.
/// </summary>
[Authorize]
[Route("v1/[controller]")]
[ApiController]
public class LiveDisplayMemeController(ISender sender) : ControllerBase
{
    // GET v1/livedisplaymeme
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LiveDisplayMemeDto>>> GetAll()
    {
        return Ok(await sender.Send(new GetLiveDisplayMemesQuery()));
    }

    // POST v1/livedisplaymeme: JSON base64 like the other image uploads, because iOS PWAs with a service worker
    // can drop multipart bodies.
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<LiveDisplayMemeDto>> Add([FromBody] Base64FileUploadDto? image)
    {
        if (image == null || !Base64FileDecoder.TryDecode(image.Base64Content, out var bytes))
        {
            return BadRequest("Image file is required.");
        }

        var contentType = ContentTypeToExtensionMapper.NormalizeContentType(image.ContentType, image.FileName);
        if (contentType == null) return BadRequest(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(contentType)) return BadRequest(WebImage.HeicMessage);

        try
        {
            using var stream = new MemoryStream(bytes);
            var meme = await sender.Send(new AddLiveDisplayMemeCommand(stream, contentType, image.FileName));
            return Created(meme.ImageUrl, meme);
        }
        catch (ArgumentException ex) when (ex.Message is WebImage.UnreadableMessage or WebImage.HeicMessage)
        {
            return BadRequest(ex.Message);
        }
    }

    // DELETE v1/livedisplaymeme/{id}
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await sender.Send(new DeleteLiveDisplayMemeCommand(id));
        return NoContent();
    }
}
