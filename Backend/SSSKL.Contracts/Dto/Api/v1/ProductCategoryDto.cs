namespace SSSKL.Contracts.Dto.Api.v1;

public class ProductCategoryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>The position on the POS, lowest first.</summary>
    public int SortOrder { get; set; }
}

/// <summary>Creates or renames a category.</summary>
public class ProductCategorySaveDto
{
    public string Name { get; set; } = string.Empty;
}

/// <summary>The new order of the categories: every category id, first one first.</summary>
public class ProductCategoryOrderDto
{
    public IList<Guid> Ids { get; set; } = new List<Guid>();
}
