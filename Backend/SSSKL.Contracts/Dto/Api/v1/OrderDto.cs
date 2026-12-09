namespace SSSKL.Contracts.Dto.Api.v1;

public class OrderDto
{
    public Guid Id { get; set; }
    public DateTime CreatedOn { get; set; }

    public Guid? ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;

    public Guid? UserId { get; set; }
    public string UserFullName { get; set; } = string.Empty;

    public int Amount { get; set; }
    public decimal Paid { get; set; }
    public string? ProfilePictureUrl { get; set; }

    /// <summary>
    /// Personal orders only: whether the member can still delete the order themselves. When false they can ask for a
    /// correction (<c>POST v1/order/{id}/correction</c>). Null in other lists.
    /// </summary>
    public bool? CanDelete { get; set; }

    /// <summary>Personal orders only: the latest correction request for this order (Pending or Rejected), if any.</summary>
    public string? CorrectionStatus { get; set; }
}

