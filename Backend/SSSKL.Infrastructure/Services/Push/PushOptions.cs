namespace SSSKL.Infrastructure.Services.Push;

/// <summary>
/// Credentials for native push to the mobile app (section <c>Push</c>). A platform without them is skipped,
/// so the API runs (and iOS can wait for the Apple Developer account) without any of these.
/// </summary>
public sealed class PushOptions
{
    public const string SectionName = "Push";

    public FcmOptions Fcm { get; set; } = new();
    public ApnsOptions Apns { get; set; } = new();
}

/// <summary>Firebase Cloud Messaging (Android): a Firebase service account key with the messaging permission.</summary>
public sealed class FcmOptions
{
    /// <summary>The service account key JSON itself (App Service setting <c>Push__Fcm__CredentialsJson</c>).</summary>
    public string? CredentialsJson { get; set; }

    /// <summary>Or a path to the key file.</summary>
    public string? CredentialsFile { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(CredentialsJson) || !string.IsNullOrWhiteSpace(CredentialsFile);
}

/// <summary>Apple Push Notification service (iOS), token-based: a .p8 key from the Apple Developer account.</summary>
public sealed class ApnsOptions
{
    /// <summary>The key's id (10 characters).</summary>
    public string? KeyId { get; set; }

    /// <summary>The Apple Developer team id.</summary>
    public string? TeamId { get; set; }

    /// <summary>The app's bundle id, sent as the apns-topic.</summary>
    public string BundleId { get; set; } = "nl.scoutingwilo.ssskl";

    /// <summary>The .p8 file's contents (PEM, "-----BEGIN PRIVATE KEY-----...").</summary>
    public string? PrivateKey { get; set; }

    /// <summary>Use the development gateway: for Debug builds run from Xcode/Rider. TestFlight and the App Store use production.</summary>
    public bool UseSandbox { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(KeyId) && !string.IsNullOrWhiteSpace(TeamId) && !string.IsNullOrWhiteSpace(PrivateKey);
}
