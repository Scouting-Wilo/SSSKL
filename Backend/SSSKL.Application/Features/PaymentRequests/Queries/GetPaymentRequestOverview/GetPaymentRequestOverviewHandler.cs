using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.PaymentRequests.Queries.GetPaymentRequestOverview;

internal sealed class GetPaymentRequestOverviewHandler(
    IApplicationUserRepository userRepository,
    IAuditRepository auditRepository,
    IWhatsAppSender whatsApp) : IRequestHandler<GetPaymentRequestOverviewQuery, PaymentRequestOverviewDto>
{
    public async ValueTask<PaymentRequestOverviewDto> Handle(GetPaymentRequestOverviewQuery request, CancellationToken cancellationToken)
    {
        var ids = await userRepository.GetConsumerIds();
        var users = await userRepository.GetByIds(ids);
        var lastRequested = await auditRepository.GetLatestByTargetUser(AuditActions.TopUpPaymentRequested, ids.ToList());

        return new PaymentRequestOverviewDto
        {
            Configured = whatsApp.IsConfigured,
            Members = users
                .Select(u => new PaymentRequestMemberDto
                {
                    UserId = u.Id,
                    FullName = u.FullName,
                    Saldo = u.Saldo,
                    PhoneNumber = string.IsNullOrWhiteSpace(u.PhoneNumber) ? null : u.PhoneNumber,
                    LastRequestedOn = lastRequested.TryGetValue(u.Id, out var on) ? on : null
                })
                .OrderBy(m => m.Saldo)
                .ThenBy(m => m.FullName, StringComparer.CurrentCultureIgnoreCase)
                .ToList()
        };
    }
}
