using System.Text.Json.Serialization;

namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A product wish with its votes, as members and admins see it.</summary>
public class ProductWishDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime CreatedOn { get; set; }
    public string CreatedById { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    /// <summary><c>open</c>, <c>added</c> or <c>declined</c>.</summary>
    public string Status { get; set; } = ProductWishStatuses.Open;
    public DateTime? StatusChangedOn { get; set; }
    public int VoteCount { get; set; }
    public bool HasVoted { get; set; }
    /// <summary>The creator (while open) or an admin may delete it.</summary>
    public bool CanDelete { get; set; }
}

public class ProductWishListDto
{
    /// <summary>Most votes first, then oldest first.</summary>
    public List<ProductWishDto> Items { get; set; } = [];
    /// <summary>The user may change the status of wishes (admins).</summary>
    public bool CanManage { get; set; }
}

public class ProductWishCreateDto
{
    [JsonRequired]
    public string Name { get; set; } = string.Empty;
    public string? Note { get; set; }
}

public class ProductWishStatusDto
{
    /// <summary><c>open</c>, <c>added</c> or <c>declined</c>.</summary>
    [JsonRequired]
    public string Status { get; set; } = string.Empty;
}

public static class ProductWishStatuses
{
    public const string Open = "open";
    public const string Added = "added";
    public const string Declined = "declined";
    /// <summary>Only for the list filter: every status.</summary>
    public const string All = "all";
}
