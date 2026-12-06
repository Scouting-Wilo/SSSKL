namespace SSSKL.Contracts.Dto.Api;

/// <summary>The signed-in user's personal calendar feed.</summary>
public class CalendarFeedDto
{
    /// <summary>The feed's path on the API (starting with <c>/api/</c>); clients prefix it with their API origin.</summary>
    public string Path { get; set; } = string.Empty;
}
