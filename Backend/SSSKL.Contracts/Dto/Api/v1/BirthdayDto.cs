namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A member's own birthday (day and month, no year); both null when not set.</summary>
public class BirthdayDto
{
    public int? Day { get; set; }
    public int? Month { get; set; }
}

/// <summary>A member whose birthday is today.</summary>
public class BirthdayMemberDto
{
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ProfilePictureUrl { get; set; }
}

/// <summary>For the live display, which runs signed out: first names only.</summary>
public class BirthdayGreetingDto
{
    public string FirstName { get; set; } = string.Empty;
}
