using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.SaldoTransfers.Queries.GetPersonalSaldoTransfers;

/// <summary>The transfers the user sent or received, newest first.</summary>
public sealed record GetPersonalSaldoTransfersQuery(string UserId, int Skip, int Take) : IRequest<PaginationObject<SaldoTransferDto>>;
