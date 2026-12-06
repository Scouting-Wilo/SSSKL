namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>What a user spent in one calendar month (Dutch time).</summary>
public class MonthlySpendingDto
{
    public int Year { get; set; }
    /// <summary>1 to 12.</summary>
    public int Month { get; set; }
    public decimal Total { get; set; }
    /// <summary>The number of items ordered.</summary>
    public int Amount { get; set; }
    /// <summary>Per product, most spent first.</summary>
    public IList<ProductSpendingDto> Products { get; set; } = new List<ProductSpendingDto>();
}

public class ProductSpendingDto
{
    public string ProductName { get; set; } = string.Empty;
    public int Amount { get; set; }
    public decimal Total { get; set; }
}
