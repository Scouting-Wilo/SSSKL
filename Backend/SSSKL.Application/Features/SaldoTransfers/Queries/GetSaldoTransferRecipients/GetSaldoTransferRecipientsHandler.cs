using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.SaldoTransfers.Queries.GetSaldoTransferRecipients;

internal sealed class GetSaldoTransferRecipientsHandler(IApplicationUserRepository userRepository)
    : IRequestHandler<GetSaldoTransferRecipientsQuery, IList<SaldoTransferRecipientDto>>
{
    public async ValueTask<IList<SaldoTransferRecipientDto>> Handle(GetSaldoTransferRecipientsQuery request, CancellationToken cancellationToken)
    {
        var ids = (await userRepository.GetConsumerIds()).Where(id => id != request.UserId).ToList();
        if (ids.Count == 0) return [];

        var users = await userRepository.GetByIds(ids);
        return users
            .Select(u => new SaldoTransferRecipientDto { Id = u.Id, FullName = u.FullName, ProfileImageId = u.ProfileImageId })
            .OrderBy(u => u.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
