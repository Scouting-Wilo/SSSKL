using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Notifications.Commands.MarkAllNotificationsRead;
using SSSKL.Application.Features.Notifications.Commands.MarkNotificationRead;
using SSSKL.Application.Features.Notifications.Commands.RegisterDevice;
using SSSKL.Application.Features.Notifications.Commands.RemoveDevice;
using SSSKL.Application.Features.Notifications.Commands.UnregisterDevice;
using SSSKL.Application.Features.Notifications.Commands.UpdateNotificationPreferences;
using SSSKL.Application.Features.Notifications.Commands.SendCustomNotification;
using SSSKL.Application.Features.Notifications.Commands.SubscribePush;
using SSSKL.Application.Features.Notifications.Commands.UnsubscribePush;
using SSSKL.Application.Features.Notifications.Queries.GetDevices;
using SSSKL.Application.Features.Notifications.Queries.GetNotificationPreferences;
using SSSKL.Application.Features.Notifications.Queries.GetNotifications;
using SSSKL.Application.Features.Notifications.Queries.GetUnreadNotificationCount;
using SSSKL.Contracts.Dto;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Constants;

using SSSKL.Web.Registrations;

namespace SSSKL.Web.Controllers.v1;

[ApiController]
[Route("v1/[controller]")]
[Authorize]
[GuestAccess] // accounts waiting for approval keep their own notifications and settings
public class NotificationsController(ISender sender, IConfiguration configuration) : ControllerBase
{
    [HttpGet("vapid-public-key")]
    [AllowAnonymous]
    public ActionResult<string> GetVapidPublicKey()
    {
        var publicKey = configuration["VAPID_PUBLIC_KEY"] ?? configuration["VapidDetails:PublicKey"];
        if (string.IsNullOrEmpty(publicKey))
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "VAPID Public Key is not configured on the server.");
        }
        return Content(publicKey, "text/plain");
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<NotificationDto>>> GetNotifications([FromQuery] bool unreadOnly = false, [FromQuery] int skip = 0, [FromQuery] int take = 20)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetNotificationsQuery(userId, unreadOnly, skip, take)));
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<int>> GetUnreadCount()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetUnreadNotificationCountQuery(userId)));
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkAsRead(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new MarkNotificationReadCommand(id, userId));
        return Ok();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new MarkAllNotificationsReadCommand(userId));
        return Ok();
    }

    [HttpPost("custom")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> SendCustomNotification(CreateCustomNotificationDto dto)
    {
        await sender.Send(new SendCustomNotificationCommand(dto));
        return Ok();
    }

    [HttpPost("subscribe")]
    public async Task<IActionResult> Subscribe(PushSubscriptionDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new SubscribePushCommand(userId, dto));
        return Ok();
    }

    [HttpPost("unsubscribe")]
    public async Task<IActionResult> Unsubscribe([FromBody] UnsubscribeDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new UnsubscribePushCommand(userId, dto.Endpoint));
        return Ok();
    }

    /// <summary>Registers the mobile app's push token (FCM or APNs) for the signed-in user.</summary>
    [HttpPost("devices")]
    public async Task<IActionResult> RegisterDevice(DevicePushTokenDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new RegisterDeviceCommand(userId, dto));
        return NoContent();
    }

    /// <summary>Stops pushes to the device (the app signs out).</summary>
    [HttpPost("devices/unregister")]
    public async Task<IActionResult> UnregisterDevice(DevicePushTokenDeleteDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new UnregisterDeviceCommand(userId, dto.Token));
        return NoContent();
    }

    /// <summary>The user's devices that get push notifications (app installs and browsers).</summary>
    [HttpGet("devices")]
    public async Task<ActionResult<IReadOnlyList<UserDeviceDto>>> GetDevices()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetDevicesQuery(userId)));
    }

    /// <summary>Stops pushes to one device from the list.</summary>
    [HttpDelete("devices/{id:guid}")]
    public async Task<IActionResult> RemoveDevice(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        await sender.Send(new RemoveDeviceCommand(userId, id));
        return NoContent();
    }

    /// <summary>The notification types the user can turn push off for, with their choice.</summary>
    [HttpGet("preferences")]
    public async Task<ActionResult<IList<NotificationPreferenceDto>>> GetPreferences()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetNotificationPreferencesQuery(userId)));
    }

    /// <summary>Changes the given types; others keep their choice. Returns all preferences.</summary>
    [HttpPut("preferences")]
    public async Task<ActionResult<IList<NotificationPreferenceDto>>> UpdatePreferences(IList<NotificationPreferenceDto> preferences)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        return Ok(await sender.Send(new UpdateNotificationPreferencesCommand(userId, preferences)));
    }
}
