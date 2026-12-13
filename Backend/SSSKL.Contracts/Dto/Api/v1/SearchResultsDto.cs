namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>The site search's results, grouped (at most a few per group). Never carries saldo.</summary>
public sealed class SearchResultsDto
{
    /// <summary>The trimmed search text the results are for.</summary>
    public string Query { get; set; } = string.Empty;
    public IReadOnlyList<SearchMemberDto> Members { get; set; } = [];
    public IReadOnlyList<SearchEventDto> Events { get; set; } = [];
    public IReadOnlyList<SearchQuoteDto> Quotes { get; set; } = [];
    public IReadOnlyList<SearchProductDto> Products { get; set; } = [];
}

/// <summary>An active member (the people the users overview shows).</summary>
public sealed record SearchMemberDto(string Id, string UserName, string FullName, string? ProfilePictureUrl);

/// <summary>An event the user may see.</summary>
public sealed record SearchEventDto(Guid Id, string Title, DateTime StartDateTime, DateTime EndDateTime, string? LocationName);

/// <summary>A quote the user may see; <see cref="Snippet"/> is a short piece of its text around the match.</summary>
public sealed record SearchQuoteDto(Guid Id, string Snippet, DateTime DateSaid);

/// <summary>A product.</summary>
public sealed record SearchProductDto(Guid Id, string Name, decimal Price);
