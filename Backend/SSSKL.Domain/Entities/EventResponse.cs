using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace SSSKL.Domain.Entities;

public class EventResponse : BaseModel
{
    [Required]
    public Guid EventId { get; set; }

    [ForeignKey("EventId")]
    public Event Event { get; set; } = default!;

    [Required]
    public string UserId { get; set; } = string.Empty;

    [ForeignKey("UserId")]
    public ApplicationUser User { get; set; } = default!;

    [Required]
    public EventResponseStatus Status { get; set; }

    /// <summary>A short note with the answer ("kom wat later"); null: none.</summary>
    [MaxLength(MaxNoteLength)]
    public string? Note { get; set; }

    public const int MaxNoteLength = 140;
}

[JsonConverter(typeof(JsonStringEnumConverter<EventResponseStatus>))]
public enum EventResponseStatus
{
    Accepted = 0,
    Declined = 1,
    /// <summary>
    /// "Misschien": only through the answer endpoint (EventAnswerDto). v1's rsvp refuses it and EventDto.UserResponse
    /// shows it as null, so released apps never see a value they don't know.
    /// </summary>
    Maybe = 2
}
