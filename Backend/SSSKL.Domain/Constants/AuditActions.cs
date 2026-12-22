namespace SSSKL.Domain.Constants;

/// <summary>
/// The actions in the audit log. The part before the dot is the category the admin page filters on.
/// Stored as text: rename one only with a data migration.
/// </summary>
public static class AuditActions
{
    public const string TopUpCreated = "TopUp.Created";
    public const string TopUpDeleted = "TopUp.Deleted";
    /// <summary>An admin charged an amount to many members at once (one entry for the batch).</summary>
    public const string TopUpBulkCharged = "TopUp.BulkCharged";
    /// <summary>A member sent saldo to another member.</summary>
    public const string TopUpTransferred = "TopUp.Transferred";
    /// <summary>An admin sent a member a payment request on WhatsApp (one entry per member it went to).</summary>
    public const string TopUpPaymentRequested = "TopUp.PaymentRequested";

    public const string OrderDeleted = "Order.Deleted";
    public const string OrderUndone = "Order.Undone";
    public const string OrderCorrectionApproved = "Order.CorrectionApproved";
    public const string OrderCorrectionRejected = "Order.CorrectionRejected";

    public const string UserUpdated = "User.Updated";
    public const string UserDeleted = "User.Deleted";

    public const string ProductCreated = "Product.Created";
    public const string ProductUpdated = "Product.Updated";
    public const string ProductDeleted = "Product.Deleted";
    public const string ProductImageUpdated = "Product.ImageUpdated";
    public const string ProductImageDeleted = "Product.ImageDeleted";
    public const string ProductCategoryCreated = "Product.CategoryCreated";
    public const string ProductCategoryUpdated = "Product.CategoryUpdated";
    public const string ProductCategoriesReordered = "Product.CategoriesReordered";
    public const string ProductCategoryDeleted = "Product.CategoryDeleted";
    /// <summary>An admin marked a product wish as added, declined or open again.</summary>
    public const string ProductWishStatusChanged = "Product.WishStatusChanged";
    public const string ProductWishDeleted = "Product.WishDeleted";

    public const string LiveDisplayMemeAdded = "LiveDisplay.MemeAdded";
    public const string LiveDisplayMemeDeleted = "LiveDisplay.MemeDeleted";

    public const string SettingUpdated = "Setting.Updated";

    public const string RoleCreated = "Role.Created";
    public const string RoleUpdated = "Role.Updated";
    public const string RoleDeleted = "Role.Deleted";

    public const string NotificationSent = "Notification.Sent";
    public const string AchievementAwarded = "Achievement.Awarded";

    /// <summary>The nightly data retention cleanup deleted old records (counts per kind in <c>After</c>).</summary>
    public const string MaintenanceRetention = "Maintenance.Retention";

    /// <summary>The categories, in the order the admin page lists them.</summary>
    public static readonly IReadOnlyList<string> Categories =
        ["TopUp", "Order", "User", "Product", "LiveDisplay", "Setting", "Role", "Notification", "Achievement", "Maintenance"];

    public static string CategoryOf(string action)
    {
        var dot = action.IndexOf('.');
        return dot < 0 ? action : action[..dot];
    }
}
