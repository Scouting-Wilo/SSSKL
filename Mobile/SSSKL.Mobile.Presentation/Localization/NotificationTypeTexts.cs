namespace SSSKL.Mobile.Presentation.Localization;

/// <summary>Dutch names of the API's notification types (the same as the website's settings).</summary>
public static class NotificationTypeTexts
{
    /// <summary>The title of a notification type (the API's name); an unknown type shows as it is.</summary>
    public static string Title(string type) => type switch
    {
        "Orders" => "Bestellingen voor jou",
        "LowBalance" => "Laag saldo",
        "SaldoTransfers" => "Saldo ontvangen",
        "MonthlyStatement" => "Maandoverzicht",
        "NewEvents" => "Nieuwe evenementen",
        "EventReminders" => "Herinneringen en wijzigingen",
        "EventPolls" => "Datumpeilingen",
        "Reactions" => "Reacties",
        "Quotes" => "Nieuwe quotes",
        "Achievements" => "Achievements",
        "LowStock" => "Lage voorraad (beheer)",
        "AdminAlerts" => "Beveiligingsmeldingen (beheer)",
        _ => type
    };

    public static string Description(string type) => type switch
    {
        "Orders" => "Als iemand anders iets voor je bestelt.",
        "LowBalance" => "Als je saldo laag wordt, en wekelijks zolang het negatief is.",
        "SaldoTransfers" => "Als een ander lid je saldo stuurt.",
        "MonthlyStatement" => "Op de 1e van de maand: wat je vorige maand besteld, opgewaardeerd en overgemaakt hebt, en je saldo.",
        "NewEvents" => "Als er een evenement wordt toegevoegd waar je bij kunt zijn.",
        "EventReminders" => "Een dag van tevoren als je komt of nog niet hebt gereageerd, en als een evenement waar je ja of misschien op zei verschuift, verhuist of niet doorgaat.",
        "EventPolls" => "Als er een datumpeiling start, en een dag voor de deadline als je nog niet hebt gereageerd.",
        "Reactions" => "Reacties op je evenementen en antwoorden op je reacties.",
        "Quotes" => "Als er een quote wordt toegevoegd.",
        "Achievements" => "Als je een achievement behaalt.",
        "LowStock" => "Als een product bijna op is.",
        "AdminAlerts" => "Bij een nieuwe beheerder, een grote opwaardering, een verwijderd account of als een beheerder tweestapsverificatie of de laatste passkey weghaalt. De e-mail komt altijd.",
        _ => ""
    };
}
