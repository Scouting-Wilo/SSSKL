using FluentValidation;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Validators.EventPolls;

public class EventPollCreateDtoValidator : AbstractValidator<EventPollCreateDto>
{
    public const int MinOptions = 2;
    public const int MaxOptions = 10;

    public EventPollCreateDtoValidator()
    {
        RuleFor(x => x.Title)
            .Must(t => !string.IsNullOrWhiteSpace(t)).WithMessage("Titel is verplicht.")
            .MaximumLength(200).WithMessage("De titel mag maximaal 200 tekens zijn.");

        RuleFor(x => x.Description)
            .MaximumLength(2000).WithMessage("De beschrijving mag maximaal 2000 tekens zijn.");

        RuleFor(x => x.Options)
            .NotNull().WithMessage($"Geef {MinOptions} tot {MaxOptions} datums op.")
            .Must(o => o != null && o.Count >= MinOptions && o.Count <= MaxOptions)
            .WithMessage($"Geef {MinOptions} tot {MaxOptions} datums op.");

        RuleForEach(x => x.Options).ChildRules(option =>
        {
            option.RuleFor(o => o.StartDateTime)
                .NotEqual(default(DateTime)).WithMessage("Elke datum heeft een begintijd nodig.");
            option.RuleFor(o => o.EndDateTime)
                .GreaterThan(o => o.StartDateTime).When(o => o.EndDateTime.HasValue)
                .WithMessage("De eindtijd moet na de begintijd liggen.");
        });

        RuleFor(x => x.Options)
            .Must(o => o == null || o.Select(x => (x.StartDateTime, x.EndDateTime)).Distinct().Count() == o.Count)
            .WithMessage("Elke datum mag maar één keer voorkomen.");
    }
}
