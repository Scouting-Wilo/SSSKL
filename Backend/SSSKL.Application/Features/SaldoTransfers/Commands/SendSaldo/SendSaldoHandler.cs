using System.Globalization;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.Logging;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.SaldoTransfers.Commands.SendSaldo;

internal sealed class SendSaldoHandler(
    IValidator<SaldoTransferCreateDto> validator,
    IApplicationUserRepository userRepository,
    ISaldoTransferRepository transferRepository,
    IUserNotifier userNotifier,
    IAuditLog auditLog,
    IAdminAlerts adminAlerts,
    ILogger<SendSaldoHandler> logger)
    : IRequestHandler<SendSaldoCommand, SaldoTransferDto>
{
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

    /// <summary>The page with the transfer form and history (the SPA's, and the app's native one).</summary>
    public const string Link = "/orders/transfer";

    public const string SenderNotAllowedMessage = "Alleen leden kunnen saldo overmaken.";
    public const string RecipientNotAllowedMessage = "Dit lid kan geen saldo ontvangen.";
    public const string SelfMessage = "Je kunt geen saldo naar jezelf sturen.";
    public const int MaxIdempotencyKeyLength = 100;
    public const string KeyTooLongMessage = "Idempotency-Key may be at most 100 characters.";
    public const string KeyReusedMessage = "Deze Idempotency-Key is al gebruikt voor een andere overboeking.";

    public async ValueTask<SaldoTransferDto> Handle(SendSaldoCommand request, CancellationToken cancellationToken)
    {
        if (request.IdempotencyKey?.Length > MaxIdempotencyKeyLength) throw new ArgumentException(KeyTooLongMessage);

        var dto = request.Transfer;
        var validation = await validator.ValidateAsync(dto, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ArgumentException(string.Join(" ", validation.Errors.Select(e => e.ErrorMessage).Distinct()));
        }

        var recipientId = dto.RecipientId.Trim();
        if (recipientId == request.SenderId) throw new ArgumentException(SelfMessage);

        var consumers = (await userRepository.GetConsumerIds()).ToHashSet(StringComparer.Ordinal);
        if (!consumers.Contains(request.SenderId)) throw new UnauthorizedAccessException(SenderNotAllowedMessage);
        if (!consumers.Contains(recipientId)) throw new ArgumentException(RecipientNotAllowedMessage);

        var message = string.IsNullOrWhiteSpace(dto.Message) ? null : dto.Message.Trim();
        var transfer = new SaldoTransfer
        {
            SenderId = request.SenderId,
            RecipientId = recipientId,
            Amount = dto.Amount,
            Message = message,
            RequestKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : $"{request.SenderId}:{request.IdempotencyKey}"
        };

        var booked = await transferRepository.Create(transfer);
        if (booked.Id != transfer.Id)
        {
            // A retry of a request that already went through: answer the same, book and notify nothing.
            if (booked.RecipientId != transfer.RecipientId || booked.Amount != transfer.Amount || booked.Message != transfer.Message)
                throw new ConflictException(KeyReusedMessage);
            return booked.ToDto(request.SenderId);
        }

        var users = await userRepository.GetByIds([request.SenderId, recipientId]);
        booked.Sender = users.First(u => u.Id == request.SenderId);
        booked.Recipient = users.First(u => u.Id == recipientId);

        await auditLog.RecordAsync(new AuditRecord(AuditActions.TopUpTransferred, "SaldoTransfer", booked.Id.ToString(),
            booked.Sender.FullName)
        {
            TargetUserId = recipientId,
            TargetUserName = booked.Recipient.UserName,
            Amount = booked.Amount,
            After = new
            {
                amount = booked.Amount,
                senderId = booked.SenderId,
                sender = booked.Sender.FullName,
                recipientId = booked.RecipientId,
                recipient = booked.Recipient.FullName,
                message = booked.Message
            }
        }, cancellationToken);
        await adminAlerts.SaldoTransferredAsync(booked.Sender.FullName, booked.Recipient.FullName, booked.Amount, cancellationToken);
        await NotifyAsync(booked);

        return booked.ToDto(request.SenderId);
    }

    private async Task NotifyAsync(SaldoTransfer transfer)
    {
        // The money moved; a failed notification must not turn it into an error for the sender.
        try
        {
            var text = $"{transfer.Sender.FullName} heeft je {transfer.Amount.ToString("C", Dutch)} gestuurd";
            await userNotifier.NotifyAsync(
                transfer.RecipientId,
                "Saldo ontvangen",
                transfer.Message is null ? $"{text}." : $"{text}: {transfer.Message}",
                Link,
                sendPush: true,
                type: NotificationType.SaldoTransfers);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Saldo transfer notification failed for transfer {TransferId}", transfer.Id);
        }
    }
}
