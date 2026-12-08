using System.Text.Json.Serialization;

namespace SSSKL.Domain.Entities;

/// <summary>
/// A member's request to take back one of their orders after they can no longer delete it themselves.
/// An admin approves it (the order is deleted and refunded) or rejects it. The order's details are copied,
/// so the request still reads correctly after the order is gone.
/// </summary>
public class OrderCorrection : BaseModel
{
    /// <summary>The order; null once an approval deleted it.</summary>
    public Guid? OrderId { get; set; }
    public Order? Order { get; set; }

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = default!;

    public string ProductName { get; set; } = string.Empty;
    public int Amount { get; set; }
    public decimal Paid { get; set; }
    public DateTime OrderCreatedOn { get; set; }

    /// <summary>Why the member says the order is wrong.</summary>
    public string Reason { get; set; } = string.Empty;

    public OrderCorrectionStatus Status { get; set; } = OrderCorrectionStatus.Pending;

    /// <summary>The admin who approved or rejected the request.</summary>
    public string? HandledById { get; set; }
    public ApplicationUser? HandledBy { get; set; }
    public DateTime? HandledOn { get; set; }
    /// <summary>The admin's note to the member, e.g. why it was rejected.</summary>
    public string? AdminNote { get; set; }
}

/// <summary>Stored as its number: never renumber.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OrderCorrectionStatus>))]
public enum OrderCorrectionStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}
