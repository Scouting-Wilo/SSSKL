using FluentValidation;
using SSSKL.Application.Features.Events;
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

        RuleFor(x => x.Repeat)
            .Must(EventRecurrence.IsKnown)
            .WithMessage("Kies elke week, elke 2 weken of elke maand om te herhalen.");

        RuleFor(x => x.RepeatUntil)
            .NotNull().When(x => EventRecurrence.IsRepeat(x.Repeat) && EventRecurrence.IsKnown(x.Repeat))
            .WithMessage("Kies tot wanneer het evenement herhaalt.");

        RuleFor(x => x.RepeatUntil)
            .Must((dto, until) => EventRecurrence.UntilDay(until!.Value) > EventRecurrence.StartDay(dto.StartDateTime!.Value))
            .When(x => EventRecurrence.IsRepeat(x.Repeat) && x.RepeatUntil.HasValue && x.StartDateTime.HasValue)
            .WithMessage("Herhalen tot moet na de eerste datum liggen.");

        RuleFor(x => x.RepeatUntil)
            .Must((dto, until) => EventRecurrence.UntilDay(until!.Value)
                <= EventRecurrence.StartDay(dto.StartDateTime!.Value).AddMonths(EventRecurrence.MaxMonths))
            .When(x => EventRecurrence.IsRepeat(x.Repeat) && x.RepeatUntil.HasValue && x.StartDateTime.HasValue)
            .WithMessage("Je kunt een evenement maximaal een jaar vooruit herhalen.");
    }
}
