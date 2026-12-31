namespace SSSKL.Domain.Constants;

public static class GlobalSettingsKeys
{
    public const string EmailSmtpServer = "EmailSmtpServer";
    public const string EmailSmtpPort = "EmailSmtpPort";
    public const string EmailSenderName = "EmailSenderName";
    public const string EmailSenderEmail = "EmailSenderEmail";
    public const string EmailSmtpUsername = "EmailSmtpUsername";
    public const string EmailSmtpPassword = "EmailSmtpPassword";

    // Cloudflare Turnstile. The sitekey and enabled flag are public (the login page needs them).
    public const string TurnstileEnabled = "TurnstileEnabled";
    public const string TurnstileSiteKey = "TurnstileSiteKey";
    public const string TurnstileSecretKey = "TurnstileSecretKey";
    public const string TurnstileAllowedHostnames = "TurnstileAllowedHostnames";

    // Push warnings. Public: the values are no secret.
    /// <summary>Saldo (euro) below which a user gets a low-saldo push. Default <see cref="DefaultLowBalanceThreshold"/>.</summary>
    public const string LowBalanceThreshold = "LowBalanceThreshold";
    public const decimal DefaultLowBalanceThreshold = 5m;

    /// <summary>Saldo (euro) below which a user gets the weekly saldo reminder. Default <see cref="DefaultSaldoReminderThreshold"/>.</summary>
    public const string SaldoReminderThreshold = "SaldoReminderThreshold";
    public const decimal DefaultSaldoReminderThreshold = 0m;

    /// <summary>Products with tracked stock at or below this number are low on stock (default 5).</summary>
    public const string LowStockThreshold = "LowStockThreshold";

    /// <summary>
    /// Admins are alerted (push, in-app and email) about top-ups above this amount in euro, either way
    /// (default <see cref="DefaultLargeTopUpAlertThreshold"/>). 0 or an empty value turns the alert off.
    /// </summary>
    public const string LargeTopUpAlertThreshold = "LargeTopUpAlertThreshold";
    public const decimal DefaultLargeTopUpAlertThreshold = 100m;

    // Orders. Public: the POS and the orders page show them.
    /// <summary>
    /// Lowest saldo (euro, may be negative) an order may leave a member with; orders that would go below it are refused.
    /// Empty means no limit.
    /// </summary>
    public const string MinimumSaldo = "MinimumSaldo";

    /// <summary>
    /// How many hours members can delete their own orders themselves (default <see cref="DefaultOrderSelfDeleteHours"/>).
    /// After that they ask an admin for a correction. 0 leaves only the short undo right after ordering.
    /// </summary>
    public const string OrderSelfDeleteHours = "OrderSelfDeleteHours";
    public const int DefaultOrderSelfDeleteHours = 24;

    // Data retention: how many days records are kept before the nightly cleanup deletes them. Public: the
    // privacy text names them. 0 keeps them forever; empty or invalid uses the default.
    /// <summary>In-app notifications (read or unread), counted from when they were sent.</summary>
    public const string RetentionNotificationsDays = "RetentionNotificationsDays";
    public const int DefaultRetentionNotificationsDays = 180;

    /// <summary>Audit log entries.</summary>
    public const string RetentionAuditDays = "RetentionAuditDays";
    public const int DefaultRetentionAuditDays = 730;

    /// <summary>App push tokens the app hasn't registered again (it does on every start) for this long.</summary>
    public const string RetentionPushTokensDays = "RetentionPushTokensDays";
    public const int DefaultRetentionPushTokensDays = 180;

    /// <summary>Event photos, counted from when they were added. Default 0: kept until removed.</summary>
    public const string RetentionEventPhotosDays = "RetentionEventPhotosDays";
    public const int DefaultRetentionEventPhotosDays = 0;

    /// <summary>How many photos one event can have (default <see cref="DefaultEventPhotosMaxPerEvent"/>). Public.</summary>
    public const string EventPhotosMaxPerEvent = "EventPhotosMaxPerEvent";
    public const int DefaultEventPhotosMaxPerEvent = 100;

    /// <summary>Accounts whose email address was never confirmed and that have no orders or top-ups.</summary>
    public const string RetentionUnconfirmedAccountDays = "RetentionUnconfirmedAccountDays";
    public const int DefaultRetentionUnconfirmedAccountDays = 7;

    /// <summary>
    /// When an admin last reset the "Ontdek SSSKL" page (ISO 8601, UTC): everyone who saw it before then gets it once
    /// more. Empty: never reset. Public.
    /// </summary>
    public const string FeatureTourResetOn = "FeatureTourResetOn";

    /// <summary>
    /// When the profile pictures uploaded before their metadata was stripped were re-encoded (ISO 8601, UTC). Set once by
    /// the one-off cleanup (<c>StripProfilePictureMetadataCommand</c>); empty: not done yet.
    /// </summary>
    public const string ProfilePictureMetadataStrippedOn = "ProfilePictureMetadataStrippedOn";

    /// <summary>
    /// When the memes that used to be built into the website were added to the live display memes (ISO 8601, UTC). Set
    /// once by the one-off import (<c>ImportDefaultMemesCommand</c>); empty: not done yet.
    /// </summary>
    public const string LiveDisplayDefaultMemesImportedOn = "LiveDisplayDefaultMemesImportedOn";

    /// <summary>
    /// The month (yyyy-MM, club time) whose monthly statement was sent last, so each month's goes out once. Set by
    /// <c>SendScheduledNotificationsCommand</c>; empty: none sent yet.
    /// </summary>
    public const string MonthlyStatementSentFor = "MonthlyStatementSentFor";

    /// <summary>
    /// The day (yyyy-MM-dd, club time) the Jaaroverzicht goes live for members. It covers the calendar year of that
    /// day (from July on) or the year before (January to June), and stays open for 60 days. Empty: not scheduled
    /// (admins can still preview it). Public.
    /// </summary>
    public const string YearInReviewLiveOn = "YearInReviewLiveOn";

    /// <summary>
    /// The Christmas look of the website and the app: <c>auto</c> (or empty, the default) from 6 December to 6 January,
    /// <c>on</c> always, <c>off</c> never. Read by the clients only. Public.
    /// </summary>
    public const string ChristmasTheme = "ChristmasTheme";

    // The kiosk screensaver (the live display page with ?kiosk=1 or ?screensaver=1). Read by the clients only.
    /// <summary><c>false</c> hides the live display behind a black screen on the kiosk screensaver. Empty: shown.</summary>
    public const string KioskScreensaverLiveDisplay = "KioskScreensaverLiveDisplay";
    /// <summary><c>false</c> turns the bouncing retro logo of the kiosk screensaver off. Empty: on.</summary>
    public const string KioskScreensaverBouncingLogo = "KioskScreensaverBouncingLogo";

    // "Zo waardeer je op" on Mijn saldo (GET v1/topup/instructions). Public: members see them.
    /// <summary>Free text on how to top up, e.g. "Maak het bedrag over met je naam erbij". Plain text, line breaks kept.</summary>
    public const string TopUpInstructions = "TopUpInstructions";
    /// <summary>The IBAN members transfer the money to.</summary>
    public const string TopUpIban = "TopUpIban";
    /// <summary>The account holder's name for <see cref="TopUpIban"/>.</summary>
    public const string TopUpAccountName = "TopUpAccountName";
    /// <summary>A payment link (https only), e.g. a bunq.me or Tikkie link.</summary>
    public const string TopUpPaymentLink = "TopUpPaymentLink";
    /// <summary><c>true</c> to show <see cref="TopUpPaymentLink"/> as a QR code on the website, to scan with a phone.</summary>
    public const string TopUpShowQr = "TopUpShowQr";

    /// <summary>
    /// The features admins switched off, comma-separated names from <see cref="AppFeatures"/> (e.g. <c>quotes,chooser</c>).
    /// Empty: everything on. Public: the clients hide what is off.
    /// </summary>
    public const string DisabledFeatures = "DisabledFeatures";

    /// <summary>Google Maps JavaScript API key of the site (referrer-restricted). Admins only.</summary>
    public const string GoogleMapsApiKey = "GoogleMapsApiKey";

    /// <summary>The "Wat is er nieuw" text the website and the app show once after an update.</summary>
    public const string WhatsNewContent = "WhatsNewContent";

    /// <summary>
    /// The only keys a caller who isn't signed in may read: what the signed-out pages (login, live display, the
    /// app's welcome page) need. Every other setting needs a session, so a new setting is never public by default.
    /// Compared case-insensitively.
    /// </summary>
    public static readonly IReadOnlySet<string> AnonymousReadableKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ChristmasTheme,
        WhatsNewContent,
        DisabledFeatures
    };

    /// <summary>
    /// Keys that are sensitive: they can be stored and used internally, but
    /// can only be retrieved by admins. Compared case-insensitively, like the settings store looks keys up.
    /// </summary>
    public static readonly IReadOnlySet<string> SensitiveKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        EmailSmtpServer,
        EmailSmtpPort,
        EmailSenderName,
        EmailSenderEmail,
        EmailSmtpUsername,
        EmailSmtpPassword,
        TurnstileSecretKey,
        GoogleMapsApiKey
    };

    /// <summary>
    /// Keys that are write-only: they can be stored and used internally, but
    /// must NEVER be returned via the API, not even to admins. Compared case-insensitively.
    /// </summary>
    public static readonly IReadOnlySet<string> WriteOnlyKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        EmailSmtpPassword,
        TurnstileSecretKey
    };

    private static readonly IReadOnlyDictionary<string, string> KnownKeys = typeof(GlobalSettingsKeys)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToDictionary(k => k, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The key as the code spells it when it is a known key in any casing (<c>emailsmtppassword</c> gives
    /// <see cref="EmailSmtpPassword"/>), otherwise the key unchanged. Settings are looked up case-insensitively,
    /// so writes use this to keep one row per key.
    /// </summary>
    public static string Normalize(string key) => KnownKeys.TryGetValue(key, out var known) ? known : key;
}
