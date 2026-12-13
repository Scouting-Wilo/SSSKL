using FluentValidation;
using SSSKL.Application.Features.Orders;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.TopUps;

/// <summary>Shared by the bulk charge and its preview: checks the request and works out who goes below the minimum.</summary>
internal static class MemberCharges
{
    public const string IneligibleMessage =
        "Alleen actieve leden kunnen worden belast (geen gearchiveerde, nog niet goedgekeurde, kiosk- of reviewaccounts).";

    public sealed record Plan(
        decimal Amount,
        string Description,
        decimal? MinimumSaldo,
        IReadOnlyList<(ApplicationUser User, decimal NewSaldo, bool BelowMinimum)> Members)
    {
        public int BelowMinimumCount => Members.Count(m => m.BelowMinimum);
        public decimal Total => Amount * Members.Count;

        public MemberChargePreviewDto ToPreview() => new()
        {
            MinimumSaldo = MinimumSaldo,
            BelowMinimumCount = BelowMinimumCount,
            Total = Total,
            Members = Members
                .Select(m => new MemberChargePreviewItemDto
                {
                    UserId = m.User.Id,
                    FullName = m.User.FullName,
                    Saldo = m.User.Saldo,
                    NewSaldo = m.NewSaldo,
                    BelowMinimum = m.BelowMinimum
                })
                .OrderByDescending(m => m.BelowMinimum)
                .ThenBy(m => m.FullName, StringComparer.CurrentCultureIgnoreCase)
                .ToList()
        };
    }

    /// <summary>
    /// Validates <paramref name="dto"/> (ArgumentException, 400) and loads the members with their saldo after the charge.
    /// Only members who order can be charged: not archived, pending (Guest only), kiosk or review accounts.
    /// </summary>
    public static async Task<Plan> PlanAsync(
        MemberChargeDto dto,
        IValidator<MemberChargeDto> validator,
        IApplicationUserRepository userRepository,
        IGlobalSettingRepository settingRepository,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(dto, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ArgumentException(string.Join(" ", validation.Errors.Select(e => e.ErrorMessage).Distinct()));
        }

        var eligible = (await userRepository.GetConsumerIds()).ToHashSet();
        if (dto.UserIds.Any(id => !eligible.Contains(id)))
        {
            throw new ArgumentException(IneligibleMessage);
        }

        var users = await userRepository.GetByIds(dto.UserIds);
        if (users.Count != dto.UserIds.Count)
        {
            throw new ArgumentException(IneligibleMessage);
        }

        var minimum = await OrderSettings.GetMinimumSaldo(settingRepository);
        var members = users
            .Select(u =>
            {
                var newSaldo = u.Saldo - dto.Amount;
                return (u, newSaldo, minimum is { } min && newSaldo < min);
            })
            .ToList();

        return new Plan(dto.Amount, dto.Description.Trim(), minimum, members);
    }
}
