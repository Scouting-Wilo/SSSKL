using FluentValidation.TestHelper;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SSSKL.Application.Validators.EventPolls;
using SSSKL.Contracts.Dto.Api;

namespace SSSKL.Application.Test.Validators;

[TestClass]
public class EventPollCreateDtoValidatorTests
{
    private readonly EventPollCreateDtoValidator _validator = new();
    private static readonly DateTime Start = new(2027, 1, 10, 19, 0, 0, DateTimeKind.Utc);

    private static EventPollCreateDto Valid(int options = 2) => new()
    {
        Title = "Kerstdiner",
        Options = Enumerable.Range(0, options)
            .Select(i => new EventPollOptionCreateDto { StartDateTime = Start.AddDays(i) })
            .ToList()
    };

    [TestMethod]
    public void Valid_Poll_HasNoErrors() =>
        _validator.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void Title_IsRequired(string title)
    {
        var dto = Valid();
        dto.Title = title;
        _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Title);
    }

    [TestMethod]
    public void Title_AtMost200() 
    {
        var dto = Valid();
        dto.Title = new string('a', 201);
        _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Title);
    }

    [TestMethod]
    public void Description_AtMost2000()
    {
        var dto = Valid();
        dto.Description = new string('a', 2001);
        _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Description);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(11)]
    public void Options_TwoToTen(int count) =>
        _validator.TestValidate(Valid(count)).ShouldHaveValidationErrorFor(x => x.Options);

    [TestMethod]
    public void Options_TenIsAllowed() =>
        _validator.TestValidate(Valid(10)).ShouldNotHaveAnyValidationErrors();

    [TestMethod]
    public void Option_EndBeforeStart_IsRejected()
    {
        var dto = Valid();
        dto.Options[0].EndDateTime = Start.AddHours(-1);
        _validator.TestValidate(dto).ShouldHaveValidationErrorFor("Options[0].EndDateTime");
    }

    [TestMethod]
    public void Option_WithoutStart_IsRejected()
    {
        var dto = Valid();
        dto.Options[1].StartDateTime = default;
        _validator.TestValidate(dto).ShouldHaveValidationErrorFor("Options[1].StartDateTime");
    }

    [TestMethod]
    public void Options_Duplicates_AreRejected()
    {
        var dto = Valid();
        dto.Options[1].StartDateTime = dto.Options[0].StartDateTime;
        _validator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Options);
    }
}
