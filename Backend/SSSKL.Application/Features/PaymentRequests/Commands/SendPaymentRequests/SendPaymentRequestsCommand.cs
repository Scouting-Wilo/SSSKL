using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.PaymentRequests.Commands.SendPaymentRequests;

/// <summary>Sends each member a payment request on WhatsApp, through the club's WhatsApp Business number.</summary>
public sealed record SendPaymentRequestsCommand(PaymentRequestCreateDto Request) : IRequest<PaymentRequestResultDto>;
