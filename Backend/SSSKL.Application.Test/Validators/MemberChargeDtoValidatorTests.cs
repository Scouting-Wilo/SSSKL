using AwesomeAssertions;
using SSSKL.Application.Validators.TopUps;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Test.Validators;

[TestClass]
public class MemberChargeDtoValidatorTests
{
    private readonly MemberChargeDtoValidator _sut = new();

    private static MemberChargeDto Valid() => new() { UserIds = ["a", "b"], Amount = 25m, Description = "Contributie 2027" };

    [TestMethod]
    public void Valid_Passes() => _sut.Validate(Valid()).IsValid.Should().BeTrue();

    [TestMethod]
    [DataRow(0)]
    [DataRow(-5)]
    [DataRow(1000.01)]
    [DataRow(1.234)]
    public void Amount_OutOfRangeOrTooPrecise_Fails(double amount)
    {
        var dto = Valid();
        dto.Amount = (decimal)amount;
        _sut.Validate(dto).IsValid.Should().BeFalse();
    }

    [TestMethod]
    public void Amount_ExactlyTheMaximum_Passes()
    {
        var dto = Valid();
        dto.Amount = MemberChargeDtoValidator.MaxAmount;
        _sut.Validate(dto).IsValid.Should().BeTrue();
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void Description_Empty_Fails(string description)
    {
        var dto = Valid();
        dto.Description = description;
        _sut.Validate(dto).IsValid.Should().BeFalse();
    }

    [TestMethod]
    public void Description_TooLong_Fails()
    {
        var dto = Valid();
        dto.Description = new string('x', 101);
        _sut.Validate(dto).IsValid.Should().BeFalse();
    }

    [TestMethod]
    public void Members_NoneTooManyOrDuplicate_Fails()
    {
        var none = Valid();
        none.UserIds = [];
        _sut.Validate(none).IsValid.Should().BeFalse();

        var tooMany = Valid();
        tooMany.UserIds = Enumerable.Range(0, MemberChargeDtoValidator.MaxMembers + 1).Select(i => $"u{i}").ToList();
        _sut.Validate(tooMany).IsValid.Should().BeFalse();

        var max = Valid();
        max.UserIds = Enumerable.Range(0, MemberChargeDtoValidator.MaxMembers).Select(i => $"u{i}").ToList();
        _sut.Validate(max).IsValid.Should().BeTrue();

        var duplicate = Valid();
        duplicate.UserIds = ["a", "a"];
        _sut.Validate(duplicate).IsValid.Should().BeFalse();
    }
}
