using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.SaldoTransfers.Commands.SendSaldo;

/// <summary>
/// Sends part of <paramref name="SenderId"/>'s saldo to another member. Never takes the sender below zero (409).
/// Only members who order can send or receive: not archived, pending, kiosk or review accounts. A repeated
/// <paramref name="IdempotencyKey"/> returns the first transfer instead of sending again (409 for a different request).
/// </summary>
public sealed record SendSaldoCommand(string SenderId, SaldoTransferCreateDto Transfer, string? IdempotencyKey = null)
    : IRequest<SaldoTransferDto>;
