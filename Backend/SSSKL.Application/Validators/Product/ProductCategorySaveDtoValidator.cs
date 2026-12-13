using FluentValidation;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Validators.Product;

public class ProductCategorySaveDtoValidator : AbstractValidator<ProductCategorySaveDto>
{
    public ProductCategorySaveDtoValidator()
    {
        RuleFor(x => x.Name)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Naam is verplicht.")
            .Must(n => (n?.Trim().Length ?? 0) <= ProductCategory.MaxNameLength)
            .WithMessage($"Naam mag maximaal {ProductCategory.MaxNameLength} tekens bevatten.");
    }
}
