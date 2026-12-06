namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>The response to placing an order: what was created and until when it can be undone.</summary>
public class OrderPlacedDto
{
    /// <summary>One order per product per user.</summary>
    public IList<Guid> OrderIds { get; set; } = new List<Guid>();

    /// <summary>Until this moment (UTC) the person who placed the orders can undo them (<c>POST v1/order/undo</c>).</summary>
    public DateTime UndoUntil { get; set; }
}

/// <summary>The orders to undo, as <see cref="OrderPlacedDto.OrderIds"/> returned them.</summary>
public class OrderUndoDto
{
    public IList<Guid> OrderIds { get; set; } = new List<Guid>();
}
