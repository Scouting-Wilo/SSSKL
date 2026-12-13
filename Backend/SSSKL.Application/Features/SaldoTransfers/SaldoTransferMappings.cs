using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.SaldoTransfers;

public static class SaldoTransferMappings
{
    /// <summary>The transfer as <paramref name="viewerId"/> sees it (<see cref="SaldoTransferDto.Incoming"/>).</summary>
    public static SaldoTransferDto ToDto(this SaldoTransfer t, string viewerId) => new()
    {
        Id = t.Id,
        CreatedOn = t.CreatedOn,
        Amount = t.Amount,
        Message = t.Message,
        SenderId = t.SenderId,
        SenderName = t.Sender?.FullName ?? string.Empty,
        RecipientId = t.RecipientId,
        RecipientName = t.Recipient?.FullName ?? string.Empty,
        Incoming = t.RecipientId == viewerId && t.SenderId != viewerId
    };
}
