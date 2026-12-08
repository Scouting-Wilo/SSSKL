namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A member's request to take back an order, as admins see it.</summary>
public class OrderCorrectionDto
{
    public Guid Id { get; set; }
    public DateTime CreatedOn { get; set; }

    /// <summary>Null once the order was deleted (after an approval, or by an admin).</summary>
    public Guid? OrderId { get; set; }
    public DateTime OrderCreatedOn { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Amount { get; set; }
    public decimal Paid { get; set; }

    public string UserId { get; set; } = string.Empty;
    public string UserFullName { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;
    /// <summary>Pending, Approved or Rejected.</summary>
    public string Status { get; set; } = string.Empty;
    public DateTime? HandledOn { get; set; }
    public string? HandledByFullName { get; set; }
    public string? AdminNote { get; set; }
}

/// <summary>The body of <c>POST v1/order/{id}/correction</c>.</summary>
public class OrderCorrectionRequestDto
{
    public string Reason { get; set; } = string.Empty;
}

/// <summary>The body of <c>POST v1/order/corrections/{id}/approve</c> and <c>/reject</c>.</summary>
public class OrderCorrectionResolveDto
{
    /// <summary>Optional note to the member.</summary>
    public string? Note { get; set; }
}
