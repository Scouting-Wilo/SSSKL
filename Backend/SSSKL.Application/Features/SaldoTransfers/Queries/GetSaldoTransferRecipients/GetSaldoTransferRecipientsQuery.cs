using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.SaldoTransfers.Queries.GetSaldoTransferRecipients;

/// <summary>The members <paramref name="UserId"/> can send saldo to (everyone who orders, but themselves), by name.</summary>
public sealed record GetSaldoTransferRecipientsQuery(string UserId) : IRequest<IList<SaldoTransferRecipientDto>>;
