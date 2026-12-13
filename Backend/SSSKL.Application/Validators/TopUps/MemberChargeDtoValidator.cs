using FluentValidation;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Validators.TopUps;

/// <summary>The form rules of a bulk charge; which members may be charged is checked by the handler.</summary>
public class MemberChargeDtoValidator : AbstractValidator<MemberChargeDto>
{
    public const decimal MaxAmount = 1000m;
    public const int MaxMembers = 500;

    public MemberChargeDtoValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Bedrag moet groter dan 0 zijn.")
            .LessThanOrEqualTo(MaxAmount).WithMessage("Bedrag mag maximaal € 1.000 zijn.")
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Bedrag mag maximaal 2 cijfers achter de komma hebben.");

        RuleFor(x => x.Description)
            .Must(d => !string.IsNullOrWhiteSpace(d)).WithMessage("Omschrijving is verplicht.")
            .MaximumLength(Domain.Entities.TopUp.MaxDescriptionLength)
            .WithMessage($"Omschrijving mag maximaal {Domain.Entities.TopUp.MaxDescriptionLength} tekens bevatten.");

        RuleFor(x => x.UserIds)
            .NotNull().WithMessage("Kies minstens één lid.")
            .Must(ids => ids.Count > 0).WithMessage("Kies minstens één lid.")
            .Must(ids => ids.Count <= MaxMembers).WithMessage($"Kies maximaal {MaxMembers} leden.")
            .Must(ids => ids.All(id => !string.IsNullOrWhiteSpace(id))).WithMessage("Ongeldig lid.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Elk lid mag maar één keer voorkomen.");
    }
}
