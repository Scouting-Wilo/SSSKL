using System.ComponentModel.DataAnnotations;

namespace SSSKL.Contracts.Dto;

/// <summary>The mobile app's push token. Platform is "Android" or "Ios".</summary>
public class DevicePushTokenDto
{
    [Required]
    [MaxLength(512)]
    public string Token { get; set; } = string.Empty;

    [Required]
    public string Platform { get; set; } = string.Empty;
}

public class DevicePushTokenDeleteDto
{
    [Required]
    [MaxLength(512)]
    public string Token { get; set; } = string.Empty;
}
