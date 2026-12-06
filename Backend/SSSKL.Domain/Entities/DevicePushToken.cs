using System.Text.Json.Serialization;

namespace SSSKL.Domain.Entities;

/// <summary>
/// A native push token of the mobile app (FCM on Android, APNs on iOS). A token belongs to one device, so
/// it moves to whoever signed in last on that device.
/// </summary>
public class DevicePushToken : BaseModel
{
    public string UserId { get; set; } = string.Empty;

    public ApplicationUser User { get; set; } = default!;

    public string Token { get; set; } = string.Empty;

    public DevicePlatform Platform { get; set; }

    /// <summary>When the app last registered the token (on every start), so stale tokens can be recognised.</summary>
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

[JsonConverter(typeof(JsonStringEnumConverter<DevicePlatform>))]
public enum DevicePlatform
{
    Android = 0,
    Ios = 1
}
