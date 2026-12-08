namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>A device that gets the user's push notifications: the mobile app or a browser.</summary>
public class UserDeviceDto
{
    public Guid Id { get; set; }

    /// <summary><c>App</c> or <c>Browser</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Android or iOS for the app; Chrome, Edge, Firefox, Safari or Browser for a browser.</summary>
    public string Platform { get; set; } = string.Empty;

    public DateTime CreatedOn { get; set; }

    /// <summary>When the app last registered (it does on every start); the creation time for a browser.</summary>
    public DateTime LastSeenOn { get; set; }
}
