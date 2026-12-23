namespace SSSKL.Mobile.Domain.Models;

/// <summary>
/// The main features admins can switch off for everyone (the website's Globale instellingen → Functies), as the API
/// names them in <see cref="CurrentUser.DisabledFeatures"/>. Same names as the API's <c>AppFeatures</c>.
/// </summary>
public static class AppFeatures
{
    public const string Quotes = "quotes";
    public const string Events = "events";
    public const string EventPolls = "eventPolls";
    public const string SaldoTransfers = "saldoTransfers";
    public const string Achievements = "achievements";
    public const string YearInReview = "yearInReview";
    /// <summary>Vingeren: app only, the API has nothing for it.</summary>
    public const string Chooser = "chooser";
    public const string ProductWishes = "productWishes";
    public const string GiftDraws = "giftDraws";
}
