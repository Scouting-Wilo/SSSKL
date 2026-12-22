using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.PaymentRequests.Queries.GetPaymentRequestOverview;

/// <summary>The members a payment request can go to (everyone who orders), with saldo, phone number and last request.</summary>
public sealed record GetPaymentRequestOverviewQuery : IRequest<PaymentRequestOverviewDto>;
