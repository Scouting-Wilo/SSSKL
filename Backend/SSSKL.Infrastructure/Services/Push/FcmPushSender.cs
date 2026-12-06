using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Options;
using DevicePlatform = SSSKL.Domain.Entities.DevicePlatform;

namespace SSSKL.Infrastructure.Services.Push;

/// <summary>Android push through Firebase Cloud Messaging (HTTP v1, via the Firebase Admin SDK). Singleton.</summary>
internal sealed class FcmPushSender(IOptions<PushOptions> options) : IPlatformPushSender, IDisposable
{
    /// <summary>The app's notification channel (Platforms/Android/PushPlatform.android.cs creates it).</summary>
    internal const string AndroidChannelId = "ssskl_default";

    private const string AppName = "ssskl-push";
    private readonly FcmOptions _options = options.Value.Fcm;
    private readonly Lazy<FirebaseMessaging> _messaging = new(() => CreateMessaging(options.Value.Fcm));

    public DevicePlatform Platform => DevicePlatform.Android;

    public bool IsConfigured => _options.IsConfigured;

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, NativePushMessage message, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(message.Url)) data["url"] = message.Url;

        // FCM now prefers Firebase Installation IDs (Fids); the app's Firebase SDK still hands out registration
        // tokens, which FCM keeps accepting. Move to Fids once the Android binding's messaging supports them.
#pragma warning disable CS0618
        var multicast = new MulticastMessage
        {
            Tokens = tokens.ToList(),
            Notification = new Notification { Title = message.Title, Body = message.Body },
            Data = data,
            Android = new AndroidConfig
            {
                Priority = Priority.High,
                TimeToLive = TimeSpan.FromDays(1),
                Notification = new AndroidNotification { ChannelId = AndroidChannelId }
            }
        };
#pragma warning restore CS0618

        var response = await _messaging.Value.SendEachForMulticastAsync(multicast, cancellationToken);

        var invalid = new List<string>();
        for (var i = 0; i < response.Responses.Count; i++)
        {
            if (response.Responses[i].Exception?.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.SenderIdMismatch)
            {
                invalid.Add(tokens[i]);
            }
        }
        return invalid;
    }

    private static FirebaseMessaging CreateMessaging(FcmOptions fcm)
    {
        var json = !string.IsNullOrWhiteSpace(fcm.CredentialsJson)
            ? fcm.CredentialsJson
            : File.ReadAllText(fcm.CredentialsFile!);
        var credential = CredentialFactory.FromJson<ServiceAccountCredential>(json).ToGoogleCredential();

        var app = FirebaseApp.GetInstance(AppName) ?? FirebaseApp.Create(new AppOptions { Credential = credential }, AppName);
        return FirebaseMessaging.GetMessaging(app);
    }

    public void Dispose()
    {
        if (_messaging.IsValueCreated)
        {
            FirebaseApp.GetInstance(AppName)?.Delete();
        }
    }
}
