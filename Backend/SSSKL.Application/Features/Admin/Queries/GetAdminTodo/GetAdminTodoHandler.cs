using Mediator;
using SSSKL.Application.Features.Orders;
using SSSKL.Application.Features.Products;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;

namespace SSSKL.Application.Features.Admin.Queries.GetAdminTodo;

internal sealed class GetAdminTodoHandler(
    IAdminOverviewRepository overviewRepository,
    IGlobalSettingRepository settings) : IRequestHandler<GetAdminTodoQuery, AdminTodoDto>
{
    public async ValueTask<AdminTodoDto> Handle(GetAdminTodoQuery request, CancellationToken cancellationToken)
    {
        var minimumSaldo = await OrderSettings.GetMinimumSaldo(settings);
        var lowStockThreshold = await LowStock.GetThreshold(settings);
        var counts = await overviewRepository.GetTodoCounts(lowStockThreshold, minimumSaldo ?? 0m);

        return new AdminTodoDto
        {
            PendingAccounts = counts.PendingAccounts,
            OpenCorrections = counts.OpenCorrections,
            OpenProductWishes = counts.OpenProductWishes,
            LowStockProducts = counts.LowStockProducts,
            MembersBelowMinimum = counts.MembersBelowMinimum,
            MinimumSaldo = minimumSaldo,
            LowStockThreshold = lowStockThreshold,
        };
    }
}
