namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A picture the live display shows between the product leaderboards.</summary>
public class LiveDisplayMemeDto
{
    public Guid Id { get; set; }

    /// <summary>Where the picture is served, e.g. <c>/api/v1/blob/meme/image/{id}</c>.</summary>
    public string ImageUrl { get; set; } = string.Empty;

    public DateTime CreatedOn { get; set; }
}
