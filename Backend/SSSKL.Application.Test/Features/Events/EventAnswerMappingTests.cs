using AwesomeAssertions;
using SSSKL.Application.Features.Events;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Events;

[TestClass]
public class EventAnswerMappingTests
{
    private static Event EventWith(params EventResponse[] responses)
    {
        var e = new Event { Title = "Kamp", CreatorId = "c" };
        foreach (var r in responses) e.Responses.Add(r);
        return e;
    }

    [TestMethod]
    public void Maybe_IsNotAV1Response_ButIsTheAnswer()
    {
        var dto = EventWith(new EventResponse { UserId = "me", Status = EventResponseStatus.Maybe, Note = "Misschien later" }).ToDto("me");

        dto.UserResponse.Should().BeNull();
        dto.UserAnswer.Should().Be("maybe");
        dto.UserNote.Should().Be("Misschien later");
        dto.MaybeUsers.Should().ContainSingle(u => u.UserId == "me" && u.Note == "Misschien later");
        dto.AcceptedUsers.Should().BeEmpty();
    }

    [TestMethod]
    public void Accepted_KeepsTheV1Response()
    {
        var dto = EventWith(new EventResponse { UserId = "me", Status = EventResponseStatus.Accepted }).ToDto("me");

        dto.UserResponse.Should().Be(EventResponseStatus.Accepted);
        dto.UserAnswer.Should().Be("yes");
    }

    [TestMethod]
    public void FromAnswer_ReadsTheThreeAnswers()
    {
        EventMappings.FromAnswer("YES").Should().Be(EventResponseStatus.Accepted);
        EventMappings.FromAnswer(" maybe ").Should().Be(EventResponseStatus.Maybe);
        EventMappings.FromAnswer("no").Should().Be(EventResponseStatus.Declined);
        EventMappings.FromAnswer("ja").Should().BeNull();
    }
}
