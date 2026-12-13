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

    /// <summary>Accounts whose email address was never confirmed and that have no orders or top-ups.</summary>
    public const string RetentionUnconfirmedAccountDays = "RetentionUnconfirmedAccountDays";
    public const int DefaultRetentionUnconfirmedAccountDays = 7;

    /// <summary>
    /// When an admin last reset the "Ontdek SSSKL" page (ISO 8601, UTC): everyone who saw it before then gets it once
    /// more. Empty: never reset. Public.
    /// </summary>
    public const string FeatureTourResetOn = "FeatureTourResetOn";

    /// <summary>
    /// Keys that are sensitive: they can be stored and used internally, but
    /// can only be retrieved by admins.
    /// </summary>
    public static readonly IReadOnlyList<string> SensitiveKeys = new List<string>
    {
        EmailSmtpServer,
        EmailSmtpPort,
        EmailSenderName,
        EmailSenderEmail,
        EmailSmtpUsername,
        EmailSmtpPassword,
        TurnstileSecretKey,
        "GoogleMapsApiKey" // Existing sensitive key found in controller
    };

    /// <summary>
    /// Keys that are write-only: they can be stored and used internally, but
    /// must NEVER be returned via the API — not even to admins.
    /// </summary>
    public static readonly IReadOnlyList<string> WriteOnlyKeys = new List<string>
    {
        EmailSmtpPassword,
        TurnstileSecretKey
    };
}
