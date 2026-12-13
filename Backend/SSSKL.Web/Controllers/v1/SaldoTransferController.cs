using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.SaldoTransfers.Commands.SendSaldo;
using SSSKL.Application.Features.SaldoTransfers.Queries.GetPersonalSaldoTransfers;
using SSSKL.Application.Features.SaldoTransfers.Queries.GetSaldoTransferRecipients;
using SSSKL.Contracts.Dto.Api.v1;
using System.Security.Claims;

namespace SSSKL.Web.Controllers.v1;

/// <summary>
/// Members send part of their saldo to each other. Unlike orders a transfer never takes the sender below zero.
/// Members and admins send; kiosk accounts are shared devices, pending guests and review accounts don't order
/// (review accounts may look at the page).
/// </summary>
[Authorize]
[Route("v1/[controller]")]
[ApiController]
public class SaldoTransferController(ISender sender) : ControllerBase
{
    private const int MaxIdempotencyKeyLength = 100;

    // GET v1/saldotransfer?skip=0&take=15 - the transfers you sent or received, newest first
    [Authorize(Roles = "User,Admin,Reviewer")]
    [HttpGet]
    public async Task<ActionResult<PaginationObject<SaldoTransferDto>>> GetPersonal([FromQuery] int skip = 0, [FromQuery] int take = 15)
    {
        var userId = GetUserId();
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetPersonalSaldoTransfersQuery(userId, skip, take)));
    }

    // GET v1/saldotransfer/recipients - who you can send saldo to
    [Authorize(Roles = "User,Admin,Reviewer")]
    [HttpGet("recipients")]
    public async Task<ActionResult<IList<SaldoTransferRecipientDto>>> GetRecipients()
    {
        var userId = GetUserId();
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new GetSaldoTransferRecipientsQuery(userId)));
    }

    // POST v1/saldotransfer - send saldo; 409 when your saldo isn't enough. An optional Idempotency-Key header
    // makes a retry return the first transfer instead of sending the money again.
    [Authorize(Roles = "User,Admin")]
    [HttpPost]
    public async Task<ActionResult<SaldoTransferDto>> Create(
        [FromBody] SaldoTransferCreateDto? dto,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null)
    {
        if (dto == null) return BadRequest();
        if (idempotencyKey?.Length > MaxIdempotencyKeyLength)
            return BadRequest($"Idempotency-Key may be at most {MaxIdempotencyKeyLength} characters.");

        var userId = GetUserId();
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await sender.Send(new SendSaldoCommand(userId, dto, idempotencyKey)));
    }

    private string? GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);
}
