using FluentValidation;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Validators.SaldoTransfers;

/// <summary>The form rules of a transfer; whether the saldo is enough is checked atomically by the repository.</summary>
public class SaldoTransferCreateDtoValidator : AbstractValidator<SaldoTransferCreateDto>
{
    /// <summary>A sanity cap against typos (500 instead of 5,00); the sender's saldo is the real limit.</summary>
    public const decimal MaxAmount = 1000m;

    public SaldoTransferCreateDtoValidator()
    {
        RuleFor(x => x.RecipientId)
            .Must(id => !string.IsNullOrWhiteSpace(id)).WithMessage("Kies naar wie je saldo stuurt.");

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Bedrag moet groter dan 0 zijn.")
            .LessThanOrEqualTo(MaxAmount).WithMessage("Bedrag mag maximaal € 1.000 zijn.")
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Bedrag mag maximaal 2 cijfers achter de komma hebben.");

        RuleFor(x => x.Message)
            .MaximumLength(SaldoTransfer.MaxMessageLength)
            .WithMessage($"Bericht mag maximaal {SaldoTransfer.MaxMessageLength} tekens bevatten.");
    }
}
