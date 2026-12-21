using AwesomeAssertions;
using SSSKL.Application.Validators.Event;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Test.Validators;

[TestClass]
public class EventCreateDtoValidatorTests
{
    private readonly EventCreateDtoValidator _validator = new();

    private static EventCreateDto Dto(string? repeat, DateTime? until) => new()
    {
        Title = "Opkomst",
        Description = "Elke week",
        StartDateTime = new DateTime(2027, 1, 5, 19, 0, 0, DateTimeKind.Utc),
        EndDateTime = new DateTime(2027, 1, 5, 21, 0, 0, DateTimeKind.Utc),
        Repeat = repeat,
        RepeatUntil = until,
    };

    [TestMethod]
    public void WithoutRepeat_IsValid() => _validator.Validate(Dto(null, null)).IsValid.Should().BeTrue();

    [TestMethod]
    public void WeeklyUntilAFewMonthsOn_IsValid() =>
        _validator.Validate(Dto("weekly", new DateTime(2027, 4, 1))).IsValid.Should().BeTrue();

    [TestMethod]
    public void UnknownRepeat_IsRefused() =>
        _validator.Validate(Dto("daily", new DateTime(2027, 4, 1))).IsValid.Should().BeFalse();

    [TestMethod]
    public void RepeatWithoutUntil_IsRefused() =>
        _validator.Validate(Dto("weekly", null)).Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("tot wanneer"));

    [TestMethod]
    public void UntilOnTheFirstDay_IsRefused() =>
        _validator.Validate(Dto("weekly", new DateTime(2027, 1, 5))).IsValid.Should().BeFalse();

    [TestMethod]
    public void UntilMoreThanAYearOn_IsRefused() =>
        _validator.Validate(Dto("monthly", new DateTime(2028, 1, 6))).Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("een jaar"));
}
