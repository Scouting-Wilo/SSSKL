using System.ComponentModel.DataAnnotations;

namespace SSSKL.Contracts.Dto.Api.v1;

public class OrderSubmitDto
{
    [MinLength(1, ErrorMessage = "Er moeten minimaal 1 of meer producten worden geselecteerd")]
    public IList<Guid> Products { get; set; } = new List<Guid>();
    [MinLength(1, ErrorMessage = "Er moeten minimaal 1 of meer gebruikers worden geselecteerd")]
    public IList<Guid> Users { get; set; } = new List<Guid>();
    [Required]
    public int Amount { get; set; } = 1;
    public bool Split { get; set; } = false;

    /// <summary>
    /// Optional: a different amount per product (product id → amount), e.g. 2 beers and 1 cola in one order.
    /// Products that aren't listed use <see cref="Amount"/>. Older clients leave it out.
    /// </summary>
    public IDictionary<Guid, int>? ProductAmounts { get; set; }

    /// <summary>The amount ordered of <paramref name="productId"/>.</summary>
    public int AmountFor(Guid productId) =>
        ProductAmounts != null && ProductAmounts.TryGetValue(productId, out var amount) ? amount : Amount;
}