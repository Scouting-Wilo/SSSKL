using FluentValidation;
using SSSKL.Contracts.Dto.Api;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Validators.Event;

public class EventCreateDtoValidator : AbstractValidator<EventCreateDto>
{
    public EventCreateDtoValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Titel is verplicht.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Beschrijving is verplicht.");

        RuleFor(x => x.StartDateTime)
            .NotEmpty().WithMessage("Startdatum is verplicht.")
            .NotEqual(default(DateTime)).WithMessage("Startdatum is verplicht.");

        RuleFor(x => x.EndDateTime)
            .NotEmpty().WithMessage("Einddatum is verplicht.")
            .NotEqual(default(DateTime)).WithMessage("Einddatum is verplicht.")
            .GreaterThanOrEqualTo(x => x.StartDateTime).WithMessage("Einddatum moet na de startdatum liggen.");

        RuleFor(x => x.MaxAttendees)
            .GreaterThan(0).When(x => x.MaxAttendees.HasValue)
            .WithMessage("Het maximum aantal deelnemers moet minstens 1 zijn.");

        RuleFor(x => x.ResponseDeadline)
            .LessThanOrEqualTo(x => x.EndDateTime)
            .When(x => x.ResponseDeadline.HasValue && x.EndDateTime.HasValue)
            .WithMessage("De aanmelddeadline moet voor het einde van het evenement liggen.");
    }
}
