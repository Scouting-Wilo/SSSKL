using Microsoft.Net.Http.Headers;
using SSSKL.Infrastructure.Hosting;
using System.Net.Mime;
using System.Text;
using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Events.Calendar;
using SSSKL.Application.Features.Events;
using SSSKL.Application.Features.Events.BringList;
using SSSKL.Application.Features.Events.Photos;
using SSSKL.Application.Features.Events.Commands.CreateEvent;
using SSSKL.Application.Features.Events.Commands.DeleteEvent;
using SSSKL.Application.Features.Events.Commands.ResetCalendarFeed;
using SSSKL.Application.Features.Events.Commands.RespondToEvent;
using SSSKL.Application.Features.Events.Commands.UpdateEvent;
using SSSKL.Application.Features.Events.Commands.UpdateEventImage;
using SSSKL.Application.Features.Events.Queries.GetCalendarFeed;
using SSSKL.Application.Features.Events.Queries.GetEventById;
using SSSKL.Application.Features.Events.Queries.GetEventCalendar;
using SSSKL.Application.Features.Events.Queries.GetEvents;
using SSSKL.Application.Features.Events.Queries.SearchPlaces;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;
using SSSKL.Web.Logging;
using SSSKL.Domain.Constants;
using SSSKL.Web.Registrations;

using SSSKL.Web.Services;


namespace SSSKL.Web.Controllers.v1;

[Authorize]
[FeatureGate(AppFeatures.Events)]
[Route("v1/[controller]")]
[ApiController]
public class EventsController(ISender sender, ILogger<EventsController> logger, IConfiguration configuration) : ControllerBase
{
    private const string UnsupportedImageMessage = "Unsupported image content type. Only JPEG, PNG, WebP, HEIC, and HEIF are allowed.";

    [HttpGet]
    public async Task<ActionResult<PaginationObject<EventDto>>> GetAll([FromQuery] int skip = 0, [FromQuery] int take = 15, [FromQuery] bool futureOnly = false, [FromQuery] string? requiredRole = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Ok(await sender.Send(new GetEventsQuery(skip, take, futureOnly, userId, requiredRole)));
    }

    [AllowAnonymous]
    [HttpGet("public")]
    public async Task<ActionResult<PaginationObject<EventDto>>> GetPublic([FromQuery] int skip = 0, [FromQuery] int take = 15, [FromQuery] bool futureOnly = false, [FromQuery] string? requiredRole = null)
    {
        return Ok(await sender.Send(new GetEventsQuery(skip, take, futureOnly, null, requiredRole)));
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EventDto>> GetById(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Ok(await sender.Send(new GetEventByIdQuery(id, userId)));
    }

    /// <summary>The event form's location search: places matching a name or address (at least 3 characters).</summary>
    [Authorize(Roles = "User,Admin")]
    [HttpGet("places")]
    public async Task<ActionResult<IReadOnlyList<PlaceDto>>> SearchPlaces([FromQuery] string? query, CancellationToken cancellationToken)
    {
        return Ok(await sender.Send(new SearchPlacesQuery(query), cancellationToken));
    }

    // GET v1/events/{id}/calendar - the event as an .ics file, for "add to calendar"
    [AllowAnonymous]
    [HttpGet("{id:guid}/calendar")]
    public async Task<IActionResult> GetCalendar(Guid id)
    {
        var ics = await sender.Send(new GetEventCalendarQuery(id, WebsiteUrl(), User.FindFirstValue(ClaimTypes.NameIdentifier)));
        return File(Encoding.UTF8.GetBytes(ics), IcsCalendar.ContentType, $"evenement-{id}.ics");
    }

    // GET v1/events/calendar/feed - the signed-in user's personal calendar feed (created on first use)
    [HttpGet("calendar/feed")]
    public async Task<ActionResult<CalendarFeedDto>> GetCalendarFeed()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var token = await sender.Send(new GetCalendarFeedTokenCommand(userId));
        return Ok(ToFeedDto(token));
    }

    // POST v1/events/calendar/feed/reset - replaces the feed URL; the old one stops working
    [HttpPost("calendar/feed/reset")]
    public async Task<ActionResult<CalendarFeedDto>> ResetCalendarFeed()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var token = await sender.Send(new GetCalendarFeedTokenCommand(userId, Reset: true));
        return Ok(ToFeedDto(token));
    }

    // GET v1/events/calendar/{token}.ics - the feed calendar apps subscribe to; the secret token is the authentication
    [AllowAnonymous]
    [HttpGet("calendar/{token}.ics")]
    public async Task<IActionResult> GetCalendarFeedFile(string token)
    {
        var ics = await sender.Send(new GetCalendarFeedQuery(token, WebsiteUrl()));
        if (ics == null) return NotFound();

        Response.Headers.CacheControl = "private, max-age=900";
        return Content(ics, IcsCalendar.ContentType);
    }

    private static CalendarFeedDto ToFeedDto(string token) => new()
    {
        Path = $"/api/v1/events/calendar/{Uri.EscapeDataString(token)}.ics"
    };

    private string WebsiteUrl() => SiteUrl.From(configuration);

    [Authorize(Roles = "User,Admin")]
    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<EventDto>> Create([FromForm] EventCreateDto dto, [FromForm] IFormFile? image)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (image != null)
        {
            var contentType = ContentTypeToExtensionMapper.NormalizeContentType(image.ContentType, image.FileName);
            if (contentType == null)
            {
                logger.LogWarning(
                    "Event image create rejected: unsupported content type. UserId={UserId}, FileName={FileName}, RawContentType={RawContentType}, Length={Length}",
                    userId, image.FileName, image.ContentType, image.Length);
                return BadRequest(UnsupportedImageMessage);
            }
            if (WebImage.IsHeic(contentType))
            {
                return BadRequest(WebImage.HeicMessage);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Event image create accepted: UserId={UserId}, FileName={FileName}, RawContentType={RawContentType}, NormalizedContentType={NormalizedContentType}, Length={Length}",
                    userId, image.FileName, image.ContentType, contentType, image.Length);
            }
            dto.ImageContentType = new ContentType(contentType);
            dto.ImageContent = image.OpenReadStream();
        }

        try
        {
            var createdEvent = await sender.Send(new CreateEventCommand(dto, userId));
            return CreatedAtAction(nameof(GetById), new { id = createdEvent.Id }, createdEvent);
        }
        catch (ArgumentException ex) when (IsImageProblem(ex))
        {
            // An image that can't be decoded (re-encoding failed): say so in Dutch, like the image endpoint.
            logger.LogWarning("Event image create rejected by handler: {Reason}", ex.Message);
            return BadRequest(ex.Message);
        }
    }

    [Authorize(Roles = "User,Admin")]
    [HttpPut("{id:guid}")]
    [HttpPost("{id:guid}")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Update(Guid id, [FromForm] EventCreateDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new UpdateEventCommand(id, dto, userId, User.IsInRole("Admin")));
        return NoContent();
    }

    // Accepts a JSON base64 payload rather than multipart/form-data: iOS PWAs with an
    // active service worker are known to strip the body from multipart POST requests.
    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/image")]
    public async Task<IActionResult> UpdateImage(Guid id, [FromBody] Base64FileUploadDto? image)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (image == null || !Base64FileDecoder.TryDecode(image.Base64Content, out var bytes))
        {
            logger.LogWarning(
                "Event image update rejected: no file content was received. EventId={EventId}, UserId={UserId}, RequestContentLength={RequestContentLength}",
                id, LogSanitizer.Clean(userId), Request.ContentLength);
            return BadRequest("Image file is required.");
        }

        var contentType = ContentTypeToExtensionMapper.NormalizeContentType(image.ContentType, image.FileName);
        if (contentType == null)
        {
            logger.LogWarning(
                "Event image update rejected: unsupported content type. EventId={EventId}, UserId={UserId}, FileName={FileName}, RawContentType={RawContentType}, Length={Length}",
                id, LogSanitizer.Clean(userId), LogSanitizer.Clean(image.FileName), LogSanitizer.Clean(image.ContentType), bytes.Length);
            return BadRequest(UnsupportedImageMessage);
        }
        if (WebImage.IsHeic(contentType))
        {
            return BadRequest(WebImage.HeicMessage);
        }

        var isAdmin = User.IsInRole("Admin");
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Event image update accepted for processing: EventId={EventId}, UserId={UserId}, IsAdmin={IsAdmin}, FileName={FileName}, RawContentType={RawContentType}, NormalizedContentType={NormalizedContentType}, Length={Length}",
                id, LogSanitizer.Clean(userId), isAdmin, LogSanitizer.Clean(image.FileName), LogSanitizer.Clean(image.ContentType),
                LogSanitizer.Clean(contentType), bytes.Length);
        }

        try
        {
            using var stream = new MemoryStream(bytes);
            await sender.Send(new UpdateEventImageCommand(id, userId, isAdmin, stream, contentType));
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            logger.LogWarning(
                ex,
                "Event image update rejected by handler: {Reason}. EventId={EventId}, UserId={UserId}, FileName={FileName}, RawContentType={RawContentType}, NormalizedContentType={NormalizedContentType}, Length={Length}",
                LogSanitizer.Clean(ex.Message), id, LogSanitizer.Clean(userId), LogSanitizer.Clean(image.FileName),
                LogSanitizer.Clean(image.ContentType), LogSanitizer.Clean(contentType), bytes.Length);
            return BadRequest(IsImageProblem(ex) ? ex.Message : UnsupportedImageMessage);
        }
    }

    private static bool IsImageProblem(ArgumentException ex) =>
        ex.Message is WebImage.UnreadableMessage or WebImage.HeicMessage;

    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new DeleteEventCommand(id, userId, User.IsInRole("Admin")));
        return NoContent();
    }

    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/rsvp")]
    public async Task<IActionResult> Respond(Guid id, [FromBody] EventResponseDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        // v1 knows Accepted and Declined only; "Misschien" goes through PUT {id}/answer.
        if (dto.Status is not (EventResponseStatus.Accepted or EventResponseStatus.Declined))
            return BadRequest("Status must be Accepted or Declined.");

        await sender.Send(new RespondToEventCommand(id, userId, dto.Status));
        return Ok();
    }

    // PUT v1/events/{id}/answer - Ja, Misschien or Nee, with an optional note; returns the event as the user sees it
    [Authorize(Roles = "User,Admin")]
    [HttpPut("{id:guid}/answer")]
    public async Task<ActionResult<EventDto>> Answer(Guid id, [FromBody] EventAnswerDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        if (EventMappings.FromAnswer(dto.Answer) is not { } status)
            return BadRequest("Answer must be yes, maybe or no.");

        await sender.Send(new RespondToEventCommand(id, userId, status, dto.Note, SetNote: true));
        return Ok(await sender.Send(new GetEventByIdQuery(id, userId)));
    }

    // GET v1/events/{id}/bringlist - "wie neemt wat mee"
    [HttpGet("{id:guid}/bringlist")]
    public async Task<ActionResult<EventBringListDto>> GetBringList(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetBringListQuery(id, userId)));
    }

    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/bringlist")]
    public async Task<ActionResult<EventBringItemDto>> AddBringItem(Guid id, [FromBody] EventBringItemCreateDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new AddBringItemCommand(id, userId, dto.Name)));
    }

    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}/bringlist/{itemId:guid}")]
    public async Task<IActionResult> DeleteBringItem(Guid id, Guid itemId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new DeleteBringItemCommand(id, itemId, userId));
        return NoContent();
    }

    // GET v1/events/{id}/photos - the photos members added
    [HttpGet("{id:guid}/photos")]
    public async Task<ActionResult<EventPhotoListDto>> GetPhotos(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetEventPhotosQuery(id, userId)));
    }

    // GET v1/events/{id}/photos/archive - every photo in one zip, streamed (404 without photos)
    [HttpGet("{id:guid}/photos/archive")]
    public async Task GetPhotosArchive(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var archive = await sender.Send(new GetEventPhotosArchiveQuery(id, userId), HttpContext.RequestAborted);
        Response.ContentType = "application/zip";
        Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
        {
            FileName = "fotos.zip",
            FileNameStar = archive.FileName
        }.ToString();
        await archive.WriteToAsync(Response.Body, HttpContext.RequestAborted);
    }

    // POST v1/events/{id}/photos - one photo, JSON base64 (like the live display memes)
    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/photos")]
    public async Task<ActionResult<EventPhotoDto>> AddPhoto(Guid id, [FromBody] Base64FileUploadDto? image)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();
        if (image == null || !Base64FileDecoder.TryDecode(image.Base64Content, out var bytes))
            return BadRequest("Image file is required.");

        var contentType = ContentTypeToExtensionMapper.NormalizeContentType(image.ContentType, image.FileName);
        if (contentType == null) return BadRequest(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(contentType)) return BadRequest(WebImage.HeicMessage);

        try
        {
            using var stream = new MemoryStream(bytes);
            var photo = await sender.Send(new AddEventPhotoCommand(id, userId, stream, contentType));
            return Created(photo.ImageUrl, photo);
        }
        catch (ArgumentException ex) when (ex.Message is WebImage.UnreadableMessage or WebImage.HeicMessage)
        {
            return BadRequest(ex.Message);
        }
    }

    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}/photos/{photoId:guid}")]
    public async Task<IActionResult> DeletePhoto(Guid id, Guid photoId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new DeleteEventPhotoCommand(id, photoId, userId));
        return NoContent();
    }

    // POST claims ("ik neem het mee"), DELETE frees it
    [Authorize(Roles = "User,Admin")]
    [HttpPost("{id:guid}/bringlist/{itemId:guid}/claim")]
    public Task<ActionResult<EventBringItemDto>> ClaimBringItem(Guid id, Guid itemId) => SetClaim(id, itemId, true);

    [Authorize(Roles = "User,Admin")]
    [HttpDelete("{id:guid}/bringlist/{itemId:guid}/claim")]
    public Task<ActionResult<EventBringItemDto>> UnclaimBringItem(Guid id, Guid itemId) => SetClaim(id, itemId, false);

    private async Task<ActionResult<EventBringItemDto>> SetClaim(Guid id, Guid itemId, bool claim)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new ClaimBringItemCommand(id, itemId, userId, claim)));
    }
}
