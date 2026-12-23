using FluentValidation;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Validators.Order;

public class OrderSubmitDtoValidator : AbstractValidator<OrderSubmitDto>
{
    public OrderSubmitDtoValidator()
    {
        RuleFor(x => x.Products)
            .NotNull().WithMessage("Producten moeten worden opgegeven")
            .Must(list => list != null && list.Count > 0).WithMessage("Er moeten minimaal 1 of meer producten worden geselecteerd");

        RuleFor(x => x.Users)
            .NotNull().WithMessage("Gebruikers moeten worden opgegeven")
            .Must(list => list != null && list.Count > 0).WithMessage("Er moeten minimaal 1 of meer gebruikers worden geselecteerd");

        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(1).WithMessage("Aantal moet minstens 1 zijn")
            .LessThanOrEqualTo(1000).WithMessage("Aantal is onredelijk groot");

        RuleForEach(x => x.ProductAmounts)
            .Must(entry => entry.Value is >= 1 and <= 1000).WithMessage("Aantal per product moet tussen 1 en 1000 liggen")
            .When(x => x.ProductAmounts != null);

        RuleFor(x => x.ProductAmounts)
            .Must((dto, amounts) => amounts == null || dto.Products == null || amounts.Keys.All(dto.Products.Contains))
            .WithMessage("Aantal per product mag alleen gekozen producten noemen");

        RuleFor(x => x.Split)
            .NotNull().WithMessage("Split moet opgegeven zijn");
    }
}
