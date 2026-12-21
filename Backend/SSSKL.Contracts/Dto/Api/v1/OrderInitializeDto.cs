using System.ComponentModel.DataAnnotations;

namespace SSSKL.Contracts.Dto.Api.v1;

public class OrderInitializeProductDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public int Stock { get; set; }
    public decimal Price { get; set; }
    /// <summary>False: the stock isn't tracked and <see cref="Stock"/> means nothing.</summary>
    public bool TrackStock { get; set; } = true;
    /// <summary>The stock is tracked and at or below the <c>LowStockThreshold</c> setting: the POS shows how many are left.</summary>
    public bool IsLowStock { get; set; }
    /// <summary>The POS group (one of <see cref="OrderInitializeDto.Categories"/>); null: no category.</summary>
    public Guid? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    /// <summary>The picture (a square JPEG); null: none.</summary>
    public string? ImageUrl { get; set; }
}

public class OrderInitializeUserDto
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? ProfilePictureUrl { get; set; }
}

public class OrderInitializeDto
{
    [MinLength(1, ErrorMessage = "Er moeten minimaal 1 of meer producten worden geselecteerd")]
    public IList<OrderInitializeProductDto> Products { get; set; } = new List<OrderInitializeProductDto>();
    [MinLength(1, ErrorMessage = "Er moeten minimaal 1 of meer gebruikers worden geselecteerd")]
    public IList<OrderInitializeUserDto> Users { get; set; } = new List<OrderInitializeUserDto>();
    [Required]
    public int Amount { get; set; } = 1;
    public bool Split { get; set; } = false;
    /// <summary>
    /// The signed-in user's most ordered products among <see cref="Products"/>, most ordered first. Clients show these first.
    /// </summary>
    public IList<Guid> FrequentProductIds { get; set; } = new List<Guid>();
    /// <summary>The product categories in POS order. Clients group <see cref="Products"/> by these.</summary>
    public IList<ProductCategoryDto> Categories { get; set; } = new List<ProductCategoryDto>();
}