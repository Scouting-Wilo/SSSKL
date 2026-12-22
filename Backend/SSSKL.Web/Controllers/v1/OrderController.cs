using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SSSKL.Application.Features.Orders.Commands.CreateOrder;
using SSSKL.Application.Features.Orders.Commands.DeleteOrder;
using SSSKL.Application.Features.Orders.Commands.RequestOrderCorrection;
using SSSKL.Application.Features.Orders.Commands.ResolveOrderCorrection;
using SSSKL.Application.Features.Orders.Commands.UndoOrders;
using SSSKL.Application.Features.Orders.Export;
using SSSKL.Application.Features.Orders.Queries.GetLatestOrders;
using SSSKL.Application.Features.Orders.Queries.GetMonthlySpending;
using SSSKL.Application.Features.Orders.Queries.GetOrderCorrections;
using SSSKL.Application.Features.Orders.Queries.GetOrderById;
using SSSKL.Application.Features.Orders.Queries.GetOrderInitialize;
using SSSKL.Application.Features.Orders.Queries.GetOrders;
using SSSKL.Application.Features.Orders.Queries.GetPersonalOrders;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Web.Controllers.v1;

[Authorize]
[Route("v1/[controller]")]
[ApiController]
public class OrderController(ISender sender) : ControllerBase
{
    /// <summary>Longest <c>Idempotency-Key</c> accepted; clients send a UUID.</summary>
    private const int MaxIdempotencyKeyLength = 100;

    // GET v1/order
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int skip = 0, [FromQuery] int take = 15)
    {
        return Ok(await sender.Send(new GetOrdersQuery(skip, take)));
    }

    // GET v1/order/personal
    [Authorize]
    [HttpGet("personal")]
    public async Task<IActionResult> GetPersonal([FromQuery] int skip = 0, [FromQuery] int take = 15)
    {
        var username = User.Identity!.Name; // non-nullable per auth
        if (string.IsNullOrWhiteSpace(username)) return Unauthorized();

        return Ok(await sender.Send(new GetPersonalOrdersQuery(username, skip, take)));
    }

    // GET v1/order/{id}
    // Admins can read any order; non-admin users can only read their own orders.
    [Authorize]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var userId = GetUserId();
        var isAdmin = User.IsInRole("Admin");

        if (!isAdmin && string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetOrderByIdQuery(id, userId, isAdmin)));
    }

    // GET v1/order/latest
    [AllowAnonymous]
    [HttpGet("latest")]
    public async Task<IActionResult> GetLatest([FromQuery] int take = 6)
    {
        return Ok(await sender.Send(new GetLatestOrdersQuery(take)));
    }

    // GET v1/order/initialize
    [Authorize]
    [HttpGet("initialize")]
    public async Task<IActionResult> GetOrderInitialize()
    {
        return Ok(await sender.Send(new GetOrderInitializeQuery(GetUserId())));
    }

    // GET v1/order/personal/monthly - what the signed-in user spent per month, oldest first
    [Authorize]
    [HttpGet("personal/monthly")]
    public async Task<ActionResult<IReadOnlyList<MonthlySpendingDto>>> GetMonthlySpending([FromQuery] int months = 12)
    {
        var userId = GetUserId();
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetMonthlySpendingQuery(userId, months)));
    }

    // POST v1/order
    // Kiosk accounts order for the users standing at the device, so their orders don't trigger
    // "someone ordered for you" notifications.
    [Authorize(Roles = "User,Admin,Kiosk")]
    [HttpPost]
    // An optional Idempotency-Key header makes a retry of the same request return the first result instead of
    // charging again (e.g. when the connection dropped before the answer arrived).
    public async Task<IActionResult> Create(
        [FromBody] OrderSubmitDto? bestelling,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
    {
        if (bestelling == null) return BadRequest();
        if (idempotencyKey?.Length > MaxIdempotencyKeyLength)
            return BadRequest($"Idempotency-Key may be at most {MaxIdempotencyKeyLength} characters.");

        var userId = GetUserId();
        var actingUserId = User.IsInRole("Kiosk") ? null : userId;
        // The body is new; older app versions ignore it.
        return Ok(await sender.Send(new CreateOrderCommand(bestelling, actingUserId, userId, idempotencyKey)));
    }

    // POST v1/order/undo - undoes orders that were just placed (see OrderPlacedDto.UndoUntil)
    [Authorize(Roles = "User,Admin,Kiosk")]
    [HttpPost("undo")]
    public async Task<IActionResult> Undo([FromBody] OrderUndoDto? dto)
    {
        if (dto == null || dto.OrderIds.Count == 0) return BadRequest();

        var userId = GetUserId();
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        await sender.Send(new UndoOrdersCommand(dto.OrderIds, userId, User.IsInRole("Admin"), NotifyOthers: !User.IsInRole("Kiosk")));
        return NoContent();
    }

    // POST v1/order/{id}/correction - ask an admin to take back one of your own orders
    [Authorize]
    [HttpPost("{id:guid}/correction")]
    public async Task<IActionResult> RequestCorrection(Guid id, [FromBody] OrderCorrectionRequestDto? dto)
    {
        var userId = GetUserId();
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new RequestOrderCorrectionCommand(id, userId, dto?.Reason ?? string.Empty)));
    }

    // GET v1/order/corrections?status=Pending - correction requests, newest first
    [Authorize(Roles = "Admin")]
    [HttpGet("corrections")]
    public async Task<IActionResult> GetCorrections([FromQuery] OrderCorrectionStatus? status = null, [FromQuery] int skip = 0, [FromQuery] int take = 15)
    {
        return Ok(await sender.Send(new GetOrderCorrectionsQuery(status, skip, take)));
    }

    // POST v1/order/corrections/{id}/approve - deletes and refunds the order
    [Authorize(Roles = "Admin")]
    [HttpPost("corrections/{id:guid}/approve")]
    public Task<IActionResult> ApproveCorrection(Guid id, [FromBody] OrderCorrectionResolveDto? dto) =>
        ResolveCorrection(id, approve: true, dto?.Note);

    // POST v1/order/corrections/{id}/reject
    [Authorize(Roles = "Admin")]
    [HttpPost("corrections/{id:guid}/reject")]
    public Task<IActionResult> RejectCorrection(Guid id, [FromBody] OrderCorrectionResolveDto? dto) =>
        ResolveCorrection(id, approve: false, dto?.Note);

    private async Task<IActionResult> ResolveCorrection(Guid id, bool approve, string? note)
    {
        var adminId = GetUserId();
        if (string.IsNullOrWhiteSpace(adminId)) return Unauthorized();

        await sender.Send(new ResolveOrderCorrectionCommand(id, adminId, approve, note));
        return NoContent();
    }

    // POST v1/order/export/csv - starts a background job that exports the orders to CSV.
    // The optional body ({ from, to }: club days, both inclusive) limits the period; without it every order is exported.
    [Authorize(Roles = "Admin")]
    [HttpPost("export/csv")]
    public async Task<IActionResult> StartCsvExport(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] OrderCsvExportRequestDto? request = null)
    {
        var (job, started) = await sender.Send(new StartOrderCsvExportCommand(GetUserId() ?? string.Empty, request?.From, request?.To));
        if (!started)
        {
            return StatusCode(StatusCodes.Status409Conflict, job);
        }

        return AcceptedAtAction(nameof(GetCsvExportStatus), new { jobId = job.Id }, job);
    }

    // GET v1/order/export/csv/{jobId} - status of a specific CSV export job
    [Authorize(Roles = "Admin")]
    [HttpGet("export/csv/{jobId:guid}")]
    public async Task<IActionResult> GetCsvExportStatus(Guid jobId)
    {
        var job = await sender.Send(new GetOrderCsvExportStatusQuery(jobId));
        if (job == null) return NotFound();
        return Ok(job);
    }

    // GET v1/order/export/csv/{jobId}/download - download the generated CSV
    [Authorize(Roles = "Admin")]
    [HttpGet("export/csv/{jobId:guid}/download")]
    public async Task<IActionResult> DownloadCsvExport(Guid jobId)
    {
        var csv = await sender.Send(new GetOrderCsvExportFileQuery(jobId));
        if (csv == null) return NotFound();

        return File(csv.Bytes, "text/csv", csv.FileName);
    }

    // DELETE v1/order/{id}
    // Admins can delete any order; non-admin users can only delete their own orders.
    [Authorize]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var userId = GetUserId();
        var isAdmin = User.IsInRole("Admin");

        if (!isAdmin && string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        await sender.Send(new DeleteOrderCommand(id, userId, isAdmin));
        return NoContent();
    }

    private string? GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
}
