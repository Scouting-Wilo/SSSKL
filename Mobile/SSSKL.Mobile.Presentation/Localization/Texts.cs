using SSSKL.Mobile.Domain.Models;

namespace SSSKL.Mobile.Presentation.Localization;

/// <summary>
/// Dutch UI strings (the SPA is Dutch-only too; wording follows Frontend language.service.ts).
/// Static properties so XAML can bind them with x:Static.
/// </summary>
public static class Texts
{
    public static string AppName => "SSSKL";
    public static string TabPos => "Kassa";
    public static string TabProfile => "Profiel";
    public static string TabEvents => "Evenementen";
    public static string TabMore => "Meer";
    public static string TabNotifications => "Notificaties";
    public static string TabSaldo => "Saldo";

    /// <summary>The line under "Notificaties" on the Profiel tab.</summary>
    public static string UnreadNotifications(int count) => count switch
    {
        <= 0 => "Geen nieuwe notificaties",
        1 => "1 nieuwe notificatie",
        _ => $"{count} nieuwe notificaties"
    };

    // Notificaties
    public static string NotificationsSubtitle => "Bekijk je recente activiteit en reacties";
    public static string MarkAllRead => "Alles gelezen";
    public static string NoNotifications => "Nog geen notificaties";
    public static string NoNotificationsHint => "Wanneer je notificaties krijgt, verschijnen ze hier.";
    public static string MarkAllReadFailed => "Markeren als gelezen mislukt. Probeer het opnieuw.";
    public static string Unread => "Ongelezen";

    // Lists
    public static string Search => "Zoeken";
    public static string Selected => "Geselecteerd";
    public static string Delete => "Verwijderen";

    // Mijn bestellingen / Mijn saldo / Saldolijst
    public static string NoOrders => "Nog geen bestellingen";
    public static string NoOrdersHint => "Wat je op de Kassa bestelt, zie je hier terug.";
    public static string ConfirmDeleteOrderTitle => "Bestelling verwijderen";
    public static string ConfirmDeleteOrder(string product) =>
        $"Weet je zeker dat je deze bestelling voor {product} wilt verwijderen? Dit kan niet ongedaan worden gemaakt.";
    public static string OrderDeleted => "Bestelling verwijderd";
    public static string OrderDeleteFailed => "Verwijderen van de bestelling mislukt.";
    public static string OrderWrong => "Klopt niet";
    public static string OrderWrongDescription(string product) => $"Melden dat de bestelling van {product} niet klopt";
    public static string CorrectionTitle => "Bestelling laten corrigeren";
    public static string CorrectionMessage(string order) =>
        $"{order}\n\nJe kunt deze bestelling niet meer zelf verwijderen. Wat klopt er niet? Een beheerder bekijkt je verzoek.";
    public static string CorrectionPlaceholder => "Bijvoorbeeld: niet besteld";
    public static string CorrectionSend => "Versturen";
    public static string CorrectionSent => "Verzoek verstuurd naar de beheerders";
    public static string CorrectionFailed => "Versturen van het verzoek mislukt.";
    public static string CorrectionPending => "Correctie aangevraagd";
    public static string TopUps => "Opwaarderingen";
    public static string NoTopUps => "Nog geen opwaarderingen";
    public static string NoTopUpsHint => "Opwaarderingen van je saldo verschijnen hier.";
    public static string SaldoFilterAll => "Alles";
    public static string SaldoFilterOrders => "Bestellingen";
    public static string SaldoFilterTopUps => "Opwaarderingen";
    public static string SaldoFilterTransfers => "Overmakingen";
    public static string SaldoHistoryEmpty => "Hier staat nog niets";
    public static string SaldoHistoryEmptyHint => "Bestellingen, opwaarderingen en overmakingen verschijnen hier.";
    public static string SaldoKindTopUp => "Opwaardering";
    public static string SaldoKindCharge => "Afschrijving";
    public static string SaldoKindOther => "Saldowijziging";
    public static string SaldoPlacedBy(string name) => $"besteld door {name}";
    public static string SaldoTransferFrom(string name) => $"Van {name}";
    public static string SaldoTransferToName(string name) => $"Naar {name}";
    public static string SaldoBalanceAfter(string saldo) => $"Saldo {saldo}";
    /// <summary>The refund line of an order an admin took back after a correction request.</summary>
    public static string SaldoKindRefund(string product) => $"Teruggestort: {product}";
    /// <summary>On the order line an approved correction took back.</summary>
    public static string SaldoRefunded => "Teruggestort";
    public static string SaldoHistoryFilteredNote => "Het saldo na elke regel staat alleen bij Alles.";
    public static string SaldoOrderActions => "Wat wil je met deze bestelling?";
    public static string SaldoOrderWrong => "Klopt niet?";
    public static string SaldoOrderCorrectionPending => "Er is al een correctie voor deze bestelling aangevraagd.";
    public static string TopUpHow => "Zo waardeer je op";
    public static string TopUpIban => "IBAN";
    public static string TopUpAccountName(string name) => $"Ten name van {name}";
    public static string TopUpCopyIban => "IBAN kopiëren";
    public static string TopUpIbanCopied => "IBAN gekopieerd";
    public static string TopUpPay => "Betalen";
    /// <summary>The Kassa refused an order for the minimum saldo: the button that opens Mijn saldo.</summary>
    public static string MinimumSaldoTopUp => "Zo waardeer je op";
    public static string SearchMembers => "Zoek een lid";
    public static string NoUsers => "Geen leden gevonden";
    public static string NoUsersHint => "Probeer een andere naam.";

    // Leaderboard
    public static string Last12Hours => "12 uur";
    public static string ThisMonth => "Maand";
    public static string AllTime => "Totaal";
    public static string Product => "Product";
    public static string NoPurchases => "Nog geen aankopen";
    public static string NoPurchasesPeriod => "Er zijn deze periode geen aankopen gedaan. Dus ik zou zeggen, bestellen maar! ;)";
    public static string Rank(int position) => $"Plek {position}";

    // Statistieken
    public static string MyStats => "Mijn statistieken";
    public static string StatsOf(string name) => $"Statistieken van {name}";
    public static string MyStatsSubtitle => "Een volledig overzicht van jouw activiteit op SSSKL.";
    public static string StatsSubtitle => "Een volledig overzicht van de activiteit van deze gebruiker op SSSKL.";
    public static string RecalculateStats => "Statistieken herberekenen";
    public static string LastRecalculated(string when) => $"Laatste herberekening: {when}";
    public static string StatsRecalculated => "Je statistieken zijn herberekend.";
    public static string StatsRecalculateTooSoon => "Je kunt statistieken maar eenmaal per zeven dagen herberekenen.";
    public static string StatsRecalculateFailed => "Statistieken konden niet worden herberekend.";
    public static string Spent => "Uitgegeven";
    public static string Streak => "Streak";
    public static string Days(int days) => days == 1 ? "1 dag" : $"{days} dagen";
    public static string SectionOrdersAndSaldo => "Bestellingen en saldo";
    public static string SectionCommunity => "Community";
    public static string SectionRecords => "Persoonlijke records";
    public static string StatTotalOrders => "Totale bestellingen";
    public static string StatItemsBought => "Gekochte items";
    public static string StatTotalSpent => "Totaal besteed";
    public static string StatTotalTopUp => "Totale opwaardering";
    public static string StatMaxSingleTopUp => "Grootste losse opwaardering";
    public static string StatMaxOrdersPerHour => "Meeste bestellingen per uur";
    public static string StatQuotes => "Quotes geplaatst";
    public static string StatQuoteVotesGiven => "Quotes gestemd";
    public static string StatQuoteVotesReceived => "Ontvangen quote-stemmen";
    public static string StatReactions => "Reacties geplaatst";
    public static string StatMemberSince => "Lid sinds";
    public static string StatMinBetweenOrders => "Kortste tijd tussen bestellingen";
    public static string StatMinBetweenTopUps => "Kortste tijd tussen opwaarderingen";
    public static string StatLastActivity => "Laatste activiteit";
    public static string StatLastOrder => "Laatste bestelling";
    public static string StatLastTopUp => "Laatste opwaardering";
    public static string NotHappenedYet => "Nog niet gebeurd";
    public static string NoData => "Geen gegevens";
    public static string Minutes(int minutes) => $"{minutes} min.";
    public static string ViewAll => "Alles bekijken";

    // Achievements
    public static string AchievementsSubtitle => "Bekijk welke achievements je hebt behaald.";
    public static string AchievementsOf(string name) => $"Achievements van {name}";
    public static string FilterAll => "Alle";
    public static string FilterEarned => "Behaald";
    public static string FilterLocked => "Nog niet";
    public static string EarnedCount(int earned, int total) => $"{earned} van {total} behaald";
    public static string AchievedOn(string date) => $"Behaald op {date}";
    public static string NotAchievedYet => "Nog niet behaald";
    public static string Locked => "Vergrendeld";
    public static string PartOf(string name) => $"Onderdeel van {name}";
    public static string EarnedBy => "Behaald door";
    public static string EarnedByCount(int count) => count == 1 ? "Behaald door 1 lid" : $"Behaald door {count} leden";
    public static string NoEarners => "Niemand heeft dit achievement nog behaald.";
    public static string AchievementNotFound => "Dit achievement bestaat niet of is niet gevonden.";
    public static string TierBronze => "Brons";
    public static string TierSilver => "Zilver";
    public static string TierGold => "Goud";
    public static string TierPlatinum => "Platina";

    // Profiel van een ander lid
    public static string NoDescriptionOther => "Dit lid heeft nog geen beschrijving toegevoegd.";
    public static string RecentAchievements => "Recente achievements";
    public static string ViewStats => "Statistieken bekijken";

    // Evenementen
    public static string EventsSubtitle => "Blijf op de hoogte van alle geplande activiteiten!";
    public static string Upcoming => "Komend";
    public static string NewEvent => "Nieuw evenement";
    public static string NoEvents => "Geen evenementen";
    public static string NoEventsHint => "Nieuwe activiteiten verschijnen hier zodra ze gepland zijn.";
    public static string Past => "Verstreken";
    public static string Attending => "Aangemeld";
    public static string NotAttending => "Afgemeld";
    public static string AttendeeCount(int count) => count == 1 ? "1 deelnemer" : $"{count} deelnemers";
    public static string Starts => "Begint";
    public static string Ends => "Eindigt";
    public static string Location => "Locatie";
    public static string OpenInMaps => "Bekijk op kaart";
    public static string Directions => "Route plannen";
    public static string MapOf(string? place) => string.IsNullOrWhiteSpace(place) ? "Kaart" : $"Kaart van {place}";
    public static string AllowedRoles => "Toegestane rollen";
    public static string AreYouComing => "Ben je erbij?";
    public static string AreYouComingHint => "Laat weten of je komt zodat we rekening kunnen houden met de planning.";
    public static string Accept => "Aanwezig";
    public static string Decline => "Afwezig";
    public static string RsvpAccepted => "Je bent aangemeld!";
    public static string RsvpDeclined => "Je bent afgemeld.";
    public static string RsvpFailed => "Aan- of afmelden mislukt.";
    public static string RsvpMaybe => "Je staat op misschien.";
    public static string AnswerMaybe => "Misschien";
    public static string AnswerNote => "Opmerking (optioneel)";
    public static string AnswerNotePlaceholder => "Bijv. ik kom wat later";
    public static string AnswerNoteSave => "Opmerking opslaan";
    public static string AnswerNoteSaved => "Opmerking opgeslagen";
    public static string BringListTitle => "Wie neemt wat mee?";
    public static string BringListEmptyManage => "Zet hier wat er mee moet; deelnemers kiezen wat zij meenemen.";
    public static string BringListAddPlaceholder => "Wat moet er mee?";
    public static string BringListAdd => "Toevoegen";
    public static string BringListClaim => "Ik neem het mee";
    public static string BringListUnclaim => "Toch niet";
    public static string BringListFree => "Vrijgeven";
    public static string BringListOpen => "Nog open";
    public static string BringListByMe => "Jij neemt dit mee";
    public static string BringListBy(string name) => $"Neemt {name} mee";
    public static string BringListRemove(string name) => $"{name} verwijderen";
    public static string BringListTaken => "Iemand anders neemt dit al mee.";
    public static string BringListFailed => "Dat lukte niet. Probeer het opnieuw.";
    public static string EventPhotos => "Foto's";
    public static string EventPhotosEmpty => "Nog geen foto's. Was je erbij? Voeg de jouwe toe.";
    public static string EventPhotosAdd => "Foto toevoegen";
    public static string EventPhotosCount(int count, int max) => $"{count} van {max}";
    public static string EventPhotoBy(string name, string when) => $"Door {name} · {when}";
    public static string EventPhotoAlt(string name) => $"Foto van {name}";
    public static string EventPhotoView => "Foto bekijken";
    public static string EventPhotoDelete => "Foto verwijderen";
    public static string EventPhotoDeleteConfirm => "Deze foto verwijderen? Dit kan niet ongedaan worden gemaakt.";
    public static string EventPhotoAdded => "Foto toegevoegd";
    public static string EventPhotoDeleted => "Foto verwijderd";
    public static string EventPhotoFailed => "De foto kon niet worden toegevoegd.";
    public static string EventPhotoTooLarge => "Deze foto is te groot (maximaal 15 MB).";
    public static string EventPhotoDeleteFailed => "De foto kon niet worden verwijderd.";
    public static string EventPhotosFull(int max) => $"Dit evenement heeft al {max} foto's.";
    public static string EventPhotosDownload => "Alle foto's downloaden";
    public static string EventPhotosDownloadFailed => "De foto's konden niet worden gedownload.";
    public static string EventPhotosArchiveName(string title) => string.IsNullOrWhiteSpace(title) ? "fotos.zip" : $"{title} - foto's.zip";
    public static string RsvpNoRole => "Je hebt niet de juiste rol om je aan te melden.";
    public static string RsvpNotPossible => "Aanmelden is niet meer mogelijk: het evenement zit vol of de deadline is verstreken.";
    public static string ResponsesClosed => "Aanmelden is gesloten";
    public static string RespondBefore(string date) => $"Aanmelden kan tot {date}";
    public static string SpotsTaken(int taken, int max) => $"{taken} van {max} plekken bezet";
    public static string EventFull => "Vol";
    public static string AddToCalendar => "Agenda";
    public static string CalendarSubscribe => "Abonneren in agenda";
    public static string CalendarSubscribeHint => "Alle evenementen in je agenda; nieuwe en gewijzigde komen er vanzelf bij.";
    public static string CalendarOpenApp => "Agenda-app";
    public static string CalendarGoogle => "Google Agenda";
    public static string CalendarShareLink => "Link delen";
    public static string CalendarShareText => "Mijn SSSKL-agenda (persoonlijke link, niet doorsturen)";
    public static string Organisers => "Organisatoren";
    public static string Attendees => "Deelnemers";
    public static string NoAttendees => "Nog geen aanmeldingen.";
    public static string Declined => "Afgemeld";
    public static string Share => "Delen";
    public static string ShareEventText(string title) => $"Meld je nu aan voor {title}!";
    public static string ChangeImage => "Afbeelding wijzigen";
    public static string ImageUpdated => "Afbeelding bijgewerkt";
    public static string ImageUpdateFailed => "Afbeelding uploaden mislukt";
    public static string ConfirmDeleteEvent => "Weet je zeker dat je dit evenement wilt verwijderen?";
    public static string DeleteEvent => "Evenement verwijderen";
    public static string EventDeleted => "Evenement verwijderd";
    public static string DeleteFailed => "Verwijderen mislukt";
    public static string EventNotFound => "Dit evenement bestaat niet (meer).";
    public static string EditEvent => "Evenement bewerken";
    public static string EventTitle => "Titel";
    public static string EventDescription => "Beschrijving";
    public static string EventDescriptionPlaceholder => "Wat gaan we doen?";
    public static string EventDescriptionLosesFormatting => "De beschrijving heeft opmaak (zoals vet, lijsten of links) die de app niet kan bewaren. Bewerk hem op de website om die te houden.";
    public static string ResponseDeadline => "Aanmelden kan tot";
    public static string ResponseDeadlineHint => "Na dit moment kan niemand zich meer aan- of afmelden.";
    public static string MaxAttendees => "Maximum aantal deelnemers";
    public static string MaxAttendeesHint => "Leeg laten voor geen limiet.";
    public static string LocationSearchPlaceholder => "Zoek een plek of adres";
    public static string LocationSearchHint => "Kies een plek uit de lijst om hem op de kaart te zetten.";
    public static string NoPlacesFound => "Geen plekken gevonden.";
    public static string UseTypedLocation(string name) => $"Gebruik „{name}” zonder kaart";
    public static string LocationNameLabel => "Naam op de pagina";
    public static string OtherLocation => "Andere locatie";
    public static string AllowedRolesHint => "Niets aangevinkt: iedereen mag komen.";
    public static string OrganisersHint => "Mede-organisatoren kunnen het evenement net als jij bewerken.";
    public static string OrganiserSearchPlaceholder => "Zoek een lid";
    public static string RemoveOrganiser(string name) => $"{name} verwijderen als organisator";
    public static string EventImageHint => "De afbeelding wijzig je op de pagina van het evenement.";
    public static string EventSaved => "Evenement opgeslagen";
    public static string EventsCreated(int count) => $"{count} evenementen aangemaakt";
    public static string EventRepeat => "Herhalen";
    public static string EventRepeatNone => "Niet";
    public static string EventRepeatWeekly => "Wekelijks";
    public static string EventRepeatBiweekly => "2-wekelijks";
    public static string EventRepeatMonthly => "Maandelijks";
    public static string EventRepeatUntil => "Tot en met";
    public static string EventRepeatHint => "Elk evenement wordt los aangemaakt: je kunt ze daarna apart aanpassen of verwijderen.";
    public static string EventRepeatPreview(int count, string lastDay) => $"Maakt {count} losse evenementen, de laatste op {lastDay}.";
    public static string EventRepeatUntilInvalid => "Kies een einddatum voor het herhalen na de eerste datum en hooguit een jaar later.";
    public static string EventSaveFailed => "Opslaan mislukt. Probeer het opnieuw.";
    public static string EditEventNotAllowed => "Je kunt alleen evenementen bewerken die je organiseert.";
    public static string EventTitleRequired => "Geef het evenement een titel.";
    public static string EventDescriptionRequired => "Geef het evenement een beschrijving.";
    public static string EventEndBeforeStart => "Het evenement moet na de start eindigen.";
    public static string EventDeadlineAfterEnd => "De aanmelddeadline moet voor het einde van het evenement liggen.";
    public static string EventMaxAttendeesInvalid => "Het maximum aantal deelnemers moet een getal van minstens 1 zijn.";

    // Datumpeilingen
    public static string Polls => "Peilingen";
    public static string PollsHint => "Kies samen een datum: geef aan wanneer je kunt.";
    public static string NewPoll => "Nieuwe peiling";
    public static string Poll => "Datumpeiling";
    public static string PollNotFound => "Deze peiling bestaat niet (meer).";
    public static string PollOpen => "Open";
    public static string PollClosed => "Gesloten";
    public static string PollAnswered => "Ingevuld";
    public static string PollNotAnswered => "Nog niet ingevuld";
    public static string PollEventCreated => "Evenement aangemaakt";
    public static string PollBy(string name) => $"Door {name}";
    public static string PollDeadline(string date) => $"Invullen kan tot {date}";
    public static string PollDeadlinePassed => "De deadline is verstreken.";
    public static string PollRespondents(int count) => count == 1 ? "1 persoon heeft gereageerd" : $"{count} mensen hebben gereageerd";
    public static string PollAnswerHint => "Geef per datum aan of je kunt.";
    public static string PollYes => "Ja";
    public static string PollMaybe => "Misschien";
    public static string PollNo => "Nee";
    public static string PollCounts(int yes, int maybe, int no) => $"{yes} ja · {maybe} misschien · {no} nee";
    public static string PollChosen => "Gekozen datum";
    public static string PollMostYes => "Meeste ja";
    public static string PollAnswerFailed => "Je antwoord opslaan is mislukt.";
    public static string PollClose => "Sluiten en datum kiezen";
    public static string PollCloseTitle => "Welke datum wordt het?";
    public static string PollClosedToast => "Peiling gesloten";
    public static string PollCloseFailed => "Sluiten mislukt.";
    public static string PollCreateEvent => "Maak evenement";
    public static string PollViewEvent => "Bekijk evenement";
    public static string EditPoll => "Peiling bewerken";
    public static string DeletePoll => "Peiling verwijderen";
    public static string ConfirmDeletePoll => "Weet je zeker dat je deze peiling met alle antwoorden wilt verwijderen?";
    public static string PollDeleted => "Peiling verwijderd";
    public static string PollAnswerAccessible(string date, string answer) => $"{date}: {answer}";

    // Quotes
    public static string QuotesSubtitle => "Grappige dingen die mensen hebben gezegd.";
    public static string NewQuote => "Nieuwe quote";
    public static string NoQuotes => "Nog geen quotes";
    public static string NoQuotesHint => "Heeft iemand iets grappigs gezegd? Zet het erin!";
    public static string Votes(int count) => count == 1 ? "1 stem" : $"{count} stemmen";
    public static string CommentCount(int count) => count == 1 ? "1 reactie" : $"{count} reacties";
    public static string Vote => "Stemmen";
    public static string VoteFailed => "Stemmen mislukt.";
    public static string ConfirmDeleteQuote => "Weet je zeker dat je deze quote wilt verwijderen?";
    public static string DeleteQuote => "Quote verwijderen";
    public static string QuoteDeleted => "Quote verwijderd";
    public static string QuoteNotFound => "Quote niet gevonden.";
    public static string EditQuote => "Quote bewerken";
    public static string EditQuoteNotAllowed => "Alleen wie de quote plaatste, wie hem zei of een beheerder kan hem bewerken.";
    public static string QuoteText => "Quote";
    public static string QuoteTextPlaceholder => "Wat werd er gezegd?";
    public static string QuoteDateSaid => "Wanneer werd het gezegd?";
    public static string QuoteAuthors => "Wie zei het?";
    public static string QuoteAuthorSearchPlaceholder => "Zoek een lid of typ een naam";
    public static string QuoteAuthorsHint => "Kies een lid, of voeg een naam toe voor iemand zonder account.";
    public static string AddQuoteAuthorName(string name) => $"“{name}” toevoegen als naam";
    public static string RemoveQuoteAuthor(string name) => $"{name} weghalen";
    public static string QuoteVisibleToRoles => "Zichtbaar voor";
    public static string QuoteVisibleToRolesHint => "Niets aangevinkt: iedereen die quotes mag zien.";
    public static string QuoteSendNotification => "Melding sturen";
    public static string QuoteSendNotificationHint => "Iedereen die de quote mag zien krijgt een melding.";
    public static string QuoteTextRequired => "Vul de quote in.";
    public static string QuoteAuthorsRequired => "Kies wie het zei.";
    public static string QuoteSaved => "Quote opgeslagen";
    public static string QuoteSaveFailed => "De quote kon niet worden opgeslagen. Probeer het opnieuw.";
    public static string SaidBy => "Gezegd door";

    // Reacties
    public static string Comments => "Reacties";
    public static string NoComments => "Nog geen reacties. Wees de eerste!";
    public static string CommentPlaceholder => "Deel je gedachten…";
    public static string Post => "Plaatsen";
    public static string Reply => "Reageren";
    public static string ReplyTo(string userName) => $"Reageren op @{userName}";
    public static string ReplyPlaceholder => "Schrijf een reactie…";
    public static string ConfirmDeleteComment => "Weet je zeker dat je deze reactie wilt verwijderen? Alle onderliggende reacties worden ook verwijderd.";
    public static string DeleteComment => "Reactie verwijderen";
    public static string CommentFailed => "Reageren mislukt.";
    public static string Likes(int count) => count == 1 ? "1 duim" : $"{count} duimen";
    public static string Hearts(int count) => count == 1 ? "1 hartje" : $"{count} hartjes";

    // Over SSSKL
    public static string ViewOnGitHub => "Bekijk op GitHub";
    public static string FreeSoftwareInfo =>
        "SSSKL is vrije software: je mag het gebruiken, aanpassen en delen onder de GNU AGPL-3.0. De broncode staat op GitHub, net als de";
    public static string ThirdPartyLicenses => "licenties van gebruikte software";
    public static string DeleteAccountInfo =>
        "Wil je jouw account verwijderen? Zorg dat je saldo op € 0,00 staat, ga naar Instellingen, open Persoonlijke gegevens en bevestig dat je jouw account wilt verwijderen. Je naam, e-mailadres en inloggegevens worden dan verwijderd; je bestellingen blijven zonder naam bewaard voor de boekhouding. Kun je niet meer inloggen? Stuur dan een mail naar";
    public static string ContactEmail => "me@ricardotill.nl";

    public static string Error => "Fout";
    public static string Ok => "OK";
    public static string Cancel => "Annuleren";
    public static string Close => "Sluiten";
    public static string LoadFailed => "Laden van gegevens mislukt";
    public static string LoadFailedHint => "Controleer je internetverbinding en probeer het opnieuw.";
    public static string Retry => "Opnieuw proberen";
    public static string RefreshFailed => "Verversen mislukt";

    public static string Products => "Producten";
    public static string People => "Voor wie";
    public static string SearchPeople => "Zoek een persoon";
    public static string Amount => "Aantal";
    public static string Split => "Splitsen";
    public static string Total => "Totaal";
    public static string PerPerson => "p.p.";
    public static string PosSelectHint => "Kies wat en voor wie";
    public static string Order => "Bestellen";
    public static string OrderPlaced => "Order geplaatst!";
    public static string Undo => "Ongedaan maken";
    public static string OrderUndone => "Bestelling ongedaan gemaakt";
    public static string UndoFailed => "Ongedaan maken is mislukt. Je kunt de bestelling nog verwijderen bij Mijn bestellingen.";
    public static string FrequentlyOrdered => "vaak besteld";
    /// <summary>On a Kassa tile when the stock is low.</summary>
    public static string StockLeft(int count) => $"Nog {count}";
    public static string PosCategoryAll => "Alles";
    public static string PosCategoryOther => "Overig";
    /// <summary>For screen readers: how many products of a Kassa category chip are selected.</summary>
    public static string CategorySelectedCount(int count) => $"{count} gekozen";
    /// <summary>For screen readers: the Kassa category chip that is on.</summary>
    public static string CategoryActive => "geselecteerd";
    /// <summary>Kassa's confirmation, e.g. "2× Bier, Cola · € 5,00".</summary>
    public static string OrderPlacedDetail(string products, int amount, string total) => $"{amount}× {products} · {total}";
    public static string OrderPlacedDetail(string description, string total) => $"{description} · {total}";
    public static string AmountPerProduct => "Aantal per product";
    public static string FewerOf(string product) => $"Minder {product}";
    public static string MoreOf(string product) => $"Meer {product}";
    public static string NewSaldo(string saldo) => $"Je saldo is nu {saldo}";
    public static string OrderFailed => "Bestelling mislukt";
    public static string GuestCannotOrder => "Gasten kunnen geen bestellingen plaatsen.";
    // Kassa's offline queue
    /// <summary>The pay panel's confirmation of an order that went into the queue.</summary>
    public static string OrderQueued => "In de wachtrij";
    public static string OrderQueuedHint => "Wordt verstuurd zodra er weer verbinding is.";
    /// <summary>The indicator on Kassa, e.g. "3 bestellingen wachten op verbinding".</summary>
    public static string QueueWaiting(int count) => count == 1 ? "1 bestelling wacht op verbinding" : $"{count} bestellingen wachten op verbinding";
    public static string QueueFailedCount(int count) => count == 1 ? "1 bestelling mislukt" : $"{count} bestellingen mislukt";
    public static string QueueTitle => "Wachtrij";
    public static string QueueExplanation =>
        "Bestellingen zonder verbinding worden op dit apparaat bewaard en automatisch verstuurd zodra er weer verbinding is. " +
        "Saldo en limieten worden pas gecontroleerd als een bestelling verstuurd wordt.";
    public static string QueueSendNow => "Nu versturen";
    public static string QueueSending => "Bezig met versturen…";
    public static string QueueRetry => "Opnieuw versturen";
    public static string QueueWaitingSection => "Wachten op verbinding";
    public static string QueueFailedSection => "Mislukt";
    public static string QueueStale => "Te oud, controleer handmatig";
    public static string QueueStaleHint =>
        "Deze bestelling is ouder dan 36 uur en wordt niet meer automatisch verstuurd. Controleer bij Mijn bestellingen " +
        "of hij al geboekt is voordat je hem opnieuw verstuurt.";
    public static string QueueWaitingForSignIn => "Log opnieuw in om de wachtrij te versturen.";
    public static string QueueEmpty => "Er wachten geen bestellingen.";
    public static string QueueStillOffline => "Nog geen verbinding. Het wordt later opnieuw geprobeerd.";
    public static string QueueSent(int count) => count == 1 ? "1 bestelling uit de wachtrij verstuurd" : $"{count} bestellingen uit de wachtrij verstuurd";
    public static string ConfirmDeleteQueuedTitle => "Uit de wachtrij verwijderen";
    public static string ConfirmDeleteQueued(string order) => $"{order} wordt niet verstuurd en niet afgerekend. Weet je het zeker?";
    /// <summary>A queued order's line, e.g. "voor Jan, Piet · 14:32".</summary>
    public static string QueuedFor(string people, string time) => $"voor {people} · {time}";
    /// <summary>Kassa shows the data it loaded last, e.g. "Offline: laatst bijgewerkt 14:32".</summary>
    public static string OfflineSince(string time) => $"Offline: laatst bijgewerkt {time}";
    public static string ReadOnlyCannotOrder => "Dit account kan geen bestellingen plaatsen.";
    public static string MembershipPendingTitle => "Je account wacht op goedkeuring";
    public static string MembershipPendingMessage =>
        "Bedankt voor je registratie! Een beheerder moet je account nog goedkeuren. Daarna kun je bestellen en zie je de leden, evenementen en quotes.";
    public static string MembershipPendingCheck => "Opnieuw controleren";
    /// <summary>On the kiosk screensaver (the live display): a tap goes back to Kassa.</summary>
    public static string KioskTapToOrder => "Tik om te bestellen";
    public static string OutOfStock => "Op";
    /// <summary>Your own row in Kassa's "Voor wie" list.</summary>
    public static string Yourself => "Jezelf";

    public static string MySaldo => "Mijn saldo";
    public static string TotalOrders => "Bestellingen";
    public static string CurrentStreak => "Huidige streak";
    public static string Achievements => "Achievements";
    public static string NoAchievements => "Nog geen achievements behaald.";
    public static string NoAchievementsTitle => "Nog geen achievements";
    public static string NoAchievementsHint => "Behaalde achievements verschijnen hier.";
    // Onboarding checklist (Profiel tab), like the SPA's "Aan de slag" card
    public static string OnboardingTitle => "Aan de slag";
    public static string OnboardingDescription => "Haal meer uit SSSKL met deze stappen.";
    public static string OnboardingProgress(int done, int total) => $"{done} van {total} gedaan";
    public static string OnboardingPasskey => "Voeg een passkey toe";
    public static string OnboardingPasskeyDescription => "Inloggen zonder wachtwoord, met je vingerafdruk of gezicht.";
    public static string OnboardingPush => "Zet pushmeldingen aan";
    public static string OnboardingPushDescription => "Hoor het meteen bij een laag saldo of een nieuw evenement.";
    public static string OnboardingPicture => "Kies een profielfoto";
    public static string OnboardingPictureDescription => "Zo herkennen anderen je op de kassa.";
    public static string OnboardingCalendar => "Abonneer op de agenda";
    public static string OnboardingCalendarDescription => $"Alle evenementen in de agenda van je telefoon: kies \"{CalendarSubscribe}\" bij Evenementen.";
    public static string OnboardingDone => "Gedaan";
    public static string OnboardingDismiss => "Verbergen";

    // "Ontdek SSSKL", like the SPA's discover page
    public static string Discover => "Ontdek SSSKL";
    public static string YearInReview(int year) => $"Jaaroverzicht {year}";
    public static string DiscoverKicker => "Welkom bij SSSKL";
    public static string DiscoverTitle => "Ontdek wat je met SSSKL kunt";
    public static string DiscoverIntro => "Bestellen, je saldo, evenementen, quotes en meer: hier zie je alles op een rij.";
    public static string DiscoverIntroNamed(string name) => $"Hoi {name}! {DiscoverIntro}";
    public static string DiscoverStart => "Naar de kassa";
    public static string DiscoverFeaturesTitle => "Wat kan er allemaal?";
    public static string DiscoverPos => "Bestellen";
    public static string DiscoverPosDescription => "Tik een drankje of snack aan en het staat op je rekening. Bestel ook voor anderen of deel de kosten.";
    public static string DiscoverSaldo => "Je saldo";
    public static string DiscoverSaldoDescription => "Zie je saldo en alles wat het veranderde: bestellingen, opwaarderingen en overmakingen. Bij een laag saldo krijg je vanzelf een seintje.";
    public static string DiscoverOrders => "Mijn bestellingen";
    public static string DiscoverOrdersDescription => "Alles wat je bestelde op een rij. Per ongeluk besteld? Maak het snel ongedaan.";
    public static string DiscoverEvents => "Evenementen";
    public static string DiscoverEventsDescription => "Zie wat er gepland staat, meld je aan en zet alles in de agenda van je telefoon.";
    public static string DiscoverQuotes => "Quotes";
    public static string DiscoverQuotesDescription => "Bewaar de beste uitspraken van de groep, reageer en stem op je favoriet.";
    public static string DiscoverLeaderboard => "Leaderboard";
    public static string DiscoverLeaderboardDescription => "Wie staat er bovenaan? Ranglijsten per product, ook live op een scherm.";
    public static string DiscoverAchievements => "Achievements";
    public static string DiscoverAchievementsDescription => "Verdien badges voor mijlpalen en verzamel ze allemaal.";
    public static string DiscoverStats => "Statistieken";
    public static string DiscoverStatsDescription => "Je favoriete producten, je langste reeks en wat je in totaal besteedde.";
    public static string DiscoverUsers => "Leden";
    public static string DiscoverUsersDescription => "Zie wie er allemaal bij zijn en bekijk elkaars profiel.";
    public static string DiscoverNotifications => "Notificaties";
    public static string DiscoverNotificationsDescription => "Mededelingen, reacties en nieuwe evenementen, ook als pushmelding.";
    public static string DiscoverChooserDescription => "Iedereen een vinger op het scherm en de app kiest wie er moet. Of maakt teams.";
    public static string DiscoverPasskeys => "Passkeys";
    public static string DiscoverPasskeysDescription => "Log in met je vingerafdruk of gezicht, zonder wachtwoord.";

    public static string ProfilePicture => "Profielfoto";
    public static string ChangeProfilePicture => "Profielfoto wijzigen";
    public static string RemoveProfilePicture => "Profielfoto verwijderen";
    public static string ConfirmRemoveProfilePicture => "Weet je zeker dat je je profielfoto wilt verwijderen?";
    public static string ProfilePictureUpdated => "Profielfoto bijgewerkt";
    public static string ProfilePictureRemoved => "Profielfoto verwijderd";
    public static string AboutMe => "Over mij";
    public static string Edit => "Bewerken";
    public static string NoDescription => "Je hebt nog niets over jezelf geschreven.";
    public static string DescriptionPlaceholder => "Vertel iets over jezelf…";
    public static string DescriptionSaved => "Je omschrijving is bijgewerkt.";
    public static string DescriptionSaveFailed => "Bijwerken van je omschrijving mislukt. Probeer het opnieuw.";
    public static string DescriptionLosesFormattingTitle => "Opmaak gaat verloren";
    public static string DescriptionLosesFormatting => "Je omschrijving heeft opmaak (zoals vet, lijsten of links) die de app niet kan bewaren. Bewerk hem op de website om die te houden.";
    public static string SaveAnyway => "Toch opslaan";
    public static string UnsavedChangesTitle => "Wijzigingen weggooien?";
    public static string UnsavedChangesMessage => "Je hebt wijzigingen die nog niet zijn opgeslagen. Als je teruggaat, ben je ze kwijt.";
    public static string Discard => "Weggooien";
    public static string Stay => "Blijven";
    public static string ProfilePictureFailed => "Profielfoto bijwerken mislukt";
    public static string Settings => "Instellingen";
    public static string Stats => "Statistieken";
    public static string MyOrders => "Mijn bestellingen";
    public static string Login => "Inloggen";
    public static string LoginWithPasskey => "Inloggen met passkey";
    public static string PasskeyNotFound => "Er staat op dit apparaat geen passkey voor SSSKL. Log in met je wachtwoord en voeg er een toe via Instellingen.";
    public static string PasskeyRejected => "Deze passkey wordt niet (meer) geaccepteerd. Log in met je wachtwoord.";
    public static string PasskeyFailed => "Inloggen met passkey mislukt. Probeer het opnieuw.";
    public static string Logo => "SSSKL-logo";
    public static string MadeWithLoveBy => "Made with ❤️ by";
    public static string Author => "Ricardo Tillemans";
    public static string OpenAuthorWebsite => "Website van Ricardo Tillemans openen";
    public static string Logout => "Uitloggen";
    public static string ConfirmLogout => "Weet je zeker dat je wilt uitloggen?";

    public static string NewAchievementTitle => "🎉 Nieuwe achievement! 🎉";
    public static string NewAchievementsTitle => "🎉 Nieuwe achievements! 🎉";
    public static string NewAchievementDescription => "Je hebt zojuist nieuwe achievement(s) ontgrendeld!";
    public static string WhatsNewTitle => "Wat is er nieuw in SSSKL?";
    public static string SessionExpired => "Je sessie is verlopen. Log opnieuw in.";

    // "Meer"
    public static string SectionGeneral => "Algemeen";
    public static string SectionAdmin => "Beheer";
    public static string SectionApp => "App";
    public static string MySaldoPage => "Mijn saldo";
    // "Vandaag" on Kassa
    public static string TodayTitle => "Vandaag";
    public static string TodayDismiss => "Verbergen tot morgen";
    public static string TodayNow => "Nu";
    public static string TodayUntilFormat => "tot {0}";
    public static string TodayGoing => "Je bent erbij";
    public static string TodayNotGoing => "Je komt niet";
    public static string TodayQuestion => "Kom je?";
    public static string TodayYes => "Ik kom";
    public static string TodayNo => "Ik kan niet";
    public static string TodayFull => "Vol";
    public static string TodayClosed => "Aanmelden is gesloten";
    public static string TodayRsvpFailed => "Je reactie kon niet worden opgeslagen.";
    public static string TodayPoll => "Peiling";
    public static string TodayPollDeadlineFormat => "Invullen vóór {0}";
    public static string TodayPollNoDeadline => "Nog niet ingevuld";

    // Admin top-up sheet
    public static string TopUpSheetTitle => "Opwaarderen";
    public static string TopUpAction => "Opwaarderen";
    public static string TopUpForFormat => "Opwaarderen voor {0}";
    public static string TopUpCurrentFormat => "Huidig saldo {0}";
    public static string TopUpAfterFormat => "Daarna {0}";
    public static string TopUpAmount => "Bedrag";
    public static string TopUpQuickAmounts => "Snel kiezen";
    public static string TopUpDescription => "Omschrijving (optioneel)";
    public static string TopUpDescriptionPlaceholder => "Bijv. contant of overboeking";
    public static string TopUpSubmit => "Opwaarderen";
    public static string TopUpInvalidAmount => "Vul een bedrag in, bijvoorbeeld 20 of 12,50.";
    public static string TopUpTooMuchFormat => "Maximaal {0} per keer.";
    public static string TopUpDoneFormat => "{0} opgewaardeerd voor {1}";
    public static string TopUpFailed => "Opwaarderen is mislukt. Probeer het opnieuw.";
    public static string TopUpUnknown => "Er kwam geen antwoord, dus het is niet zeker of het is gelukt. Kijk eerst naar het saldo voordat je het opnieuw probeert.";
    public static string TopUpViewProfile => "Profiel bekijken";
    public static string MemberSaldo => "Saldo";

    public static string SaldoTransferPage => "Saldo overmaken";
    public static string SaldoTransferHint => "Stuur een deel van je saldo naar een ander lid. Je kunt alleen versturen wat je hebt: je saldo gaat hierdoor nooit onder € 0.";
    public static string SaldoTransferTo => "Naar";
    public static string SaldoTransferChoose => "Kies een lid";
    public static string SaldoTransferAmount => "Bedrag";
    public static string SaldoTransferAmountPlaceholder => "0,00";
    public static string SaldoTransferMaxFormat => "Maximaal {0}";
    public static string SaldoTransferMessage => "Bericht (optioneel)";
    public static string SaldoTransferMessagePlaceholder => "Bijv. pizza van vrijdag";
    public static string SaldoTransferSend => "Versturen";
    public static string SaldoTransferConfirmTitle => "Saldo versturen?";
    public static string SaldoTransferConfirmFormat => "{0} naar {1}. Je saldo wordt daarna {2}.";
    public static string SaldoTransferSentFormat => "{0} gestuurd naar {1}";
    public static string SaldoTransferFailed => "Versturen is mislukt. Probeer het opnieuw.";
    public static string SaldoTransferInvalidAmount => "Vul een bedrag in, bijvoorbeeld 2,50.";
    public static string SaldoTransferTooMuch => "Zoveel saldo heb je niet.";
    public static string SaldoTransferNoSaldo => "Je hebt nu geen saldo om over te maken.";
    public static string SaldoTransferReadOnly => "Met dit account kun je geen saldo overmaken.";
    public static string SaldoTransferHistory => "Overboekingen";
    public static string SaldoTransferNone => "Nog geen overboekingen";
    public static string SaldoTransferNoneHint => "Wat je stuurt en ontvangt, verschijnt hier.";
    public static string SaldoTransferFromFormat => "Van {0}";
    public static string SaldoTransferToFormat => "Naar {0}";
    public static string DiscoverTransfer => "Saldo overmaken";
    public static string DiscoverTransferDescription => "Iets voorgeschoten of samen betaald? Stuur een deel van je saldo naar een ander lid.";
    public static string Notifications => "Notificaties";
    public static string Events => "Evenementen";
    public static string MonthlySpending => "Uitgaven per maand";
    public static string MonthlySpendingYear(string total) => $"Afgelopen jaar {total}";
    public static string MonthlySpendingNone => "Geen bestellingen deze maand.";
    public static string Quotes => "Quotes";
    public static string Leaderboard => "Leaderboard";
    public static string SaldoList => "Saldolijst";
    public static string SaldoTotal => "Totaal saldo";
    public static string About => "Over SSSKL";
    public static string AdminOrders => "Bestellingen";
    public static string AdminTodo => "Te doen";
    public static string AdminTreasury => "Penningmeester";
    public static string AdminProducts => "Producten";
    public static string AdminTopUps => "Opwaarderingen";
    public static string AdminUsers => "Gebruikers";
    public static string AdminRoles => "Rollen";
    public static string AdminAchievements => "Achievements";
    public static string AdminAnnouncements => "Mededelingen";
    public static string AdminLiveDisplayMemes => "Live display memes";
    public static string AdminSendNotification => "Notificatie verzenden";
    public static string AdminGlobalSettings => "Globale instellingen";
    public static string AdminAuditLog => "Auditlog";
    public static string ViewProfile => "Bekijk je profiel";
    public static string SecondFactorRequiredTitle => "Beveilig je beheerdersaccount";
    public static string SecondFactorRequiredMessage => "Beheerpagina's werken pas als je tweestapsverificatie of een passkey hebt ingesteld.";
    public static string SecondFactorSetUp => "Nu instellen";

    // Vingeren (finger chooser)
    public static string Chooser => "Vingeren";
    public static string ChooserWinners => "Winnaars";
    public static string ChooserTeams => "Teams";
    public static string ChooserFewer => "Minder";
    public static string ChooserMore => "Meer";
    public static string ChooserHint => "Leg allemaal een vinger op het scherm";
    public static string ChooserHold => "Blijf liggen…";
    public static string ChooserLift => "Til je vingers op voor een nieuwe ronde";
    public static string WinnerCount(int count) => count == 1 ? "1 winnaar" : $"{count} winnaars";
    public static string TeamCount(int count) => $"{count} teams";
    public static string ChooserNeedMore(int count) => count == 1 ? "Nog 1 vinger nodig" : $"Nog {count} vingers nodig";

    // Settings
    public static string SectionProfile => "Profiel";
    public static string SectionAppearance => "Weergave";
    public static string SectionNotifications => "Pushmeldingen";
    public static string PushHint => "Kies waarvoor je een pushmelding krijgt. In Notificaties zie je ze altijd.";
    public static string PushUnavailable => "Pushmeldingen werken nog niet in deze versie van de app.";
    public static string PushAllowed => "Meldingen staan aan op deze telefoon.";
    public static string PushBlocked => "Meldingen staan uit in de instellingen van je telefoon.";
    public static string PushNotAsked => "Je hebt nog geen toestemming gegeven voor meldingen.";
    public static string PushAllow => "Meldingen toestaan";
    public static string PushOpenSettings => "Instellingen openen";
    public static string PushSaveFailed => "Je meldingsinstelling kon niet worden opgeslagen.";

    public static string SectionAccount => "Account";
    public static string SectionAbout => "Over";
    public static string FirstName => "Voornaam";
    public static string LastName => "Achternaam";
    public static string PhoneNumber => "Telefoonnummer";
    public static string Save => "Opslaan";
    public static string SettingsSaved => "Je instellingen zijn bijgewerkt.";
    public static string SettingsSaveFailed => "Bijwerken van instellingen mislukt. Probeer het opnieuw.";
    public static string Roles => "Rollen";
    public static string NoRoles => "Geen rollen";
    public static string ColorMode => "Kleurmodus";
    public static string ColorModeHint => "'Systeem' volgt de instelling van je telefoon.";
    public static string FestiveTitle => "Kerstsfeer";
    public static string FestiveHint => "Lichtjes, sneeuw en een feestelijk live dashboard tijdens de feestdagen.";
    public static string ThemeAuto => "Systeem";
    public static string ThemeLight => "Licht";
    public static string ThemeDark => "Donker";
    public static string Email => "E-mailadres";
    public static string EmailConfirmed => "Bevestigd";
    public static string EmailUnconfirmed => "Onbevestigd";
    public static string PasswordAndPasskeys => "Wachtwoord en passkeys";
    public static string TwoFactor => "Tweestapsverificatie";
    public static string On => "Aan";
    public static string Off => "Uit";
    public static string PersonalData => "Persoonlijke gegevens";
    public static string Birthday => "Verjaardag";
    public static string AppLockTitle => "App vergrendelen";
    public static string AppLockHint => "Vraag Face ID, je vingerafdruk of de code van je telefoon bij het openen en na 5 minuten weg.";
    public static string AppLockConfirmReason => "Bevestig om de app te vergrendelen";
    public static string AppLockUnlockReason => "Ontgrendel SSSKL";
    public static string AppLockNotTurnedOn => "Dat lukte niet. Stel een schermvergrendeling in op je telefoon en probeer het opnieuw.";
    public static string AppLocked => "SSSKL is vergrendeld";
    public static string AppLockedHint => "Ontgrendel met Face ID, je vingerafdruk of de code van je telefoon.";
    public static string Unlock => "Ontgrendelen";
    public static string AppVersion => "Versie";

    // Site search (Meer tab)
    public static string SiteSearchPlaceholder => "Zoek leden, evenementen, quotes, producten…";
    public static string SiteSearchHint => "Typ minstens 2 tekens om leden, evenementen, quotes en producten te zoeken.";
    public static string SiteSearchFailed => "Zoeken is mislukt. Probeer het opnieuw.";
    public static string SiteSearchNoResults(string query) => $"Niets gevonden voor „{query}”.";
    public static string SiteSearchGroupPages => "Pagina's";
    public static string SiteSearchGroupMembers => "Leden";
    public static string SiteSearchGroupEvents => "Evenementen";
    public static string SiteSearchGroupQuotes => "Quotes";
    public static string SiteSearchGroupProducts => "Producten";
    // Home-screen widget (Android) and the app icon's quick actions
    public static string WidgetSaldo => "Saldo";
    public static string WidgetNextEvent => "Volgend evenement";
    public static string WidgetNoEvent => "Geen evenement waar je bij bent";
    public static string WidgetSignedOut => "Log in in de app";
    /// <summary>When the app last wrote the widget's data, e.g. "bijgewerkt 14:03".</summary>
    public static string WidgetUpdated(string time) => $"bijgewerkt {time}";

    // Productwensen
    public static string ProductWishes => "Productwensen";
    public static string GiftDraws => "Lootjes trekken";
    public static string ProductWishesHint => "Mis je iets in de bar? Doe een wens en stem op die van anderen.";
    public static string ProductWishesOpen => "Open";
    public static string ProductWishesAdded => "Toegevoegd";
    public static string ProductWishesDeclined => "Afgewezen";
    public static string ProductWishesEmpty => "Nog geen wensen. Doe de eerste!";
    public static string ProductWishesEmptyAdded => "Nog geen wensen toegevoegd.";
    public static string ProductWishesEmptyDeclined => "Geen afgewezen wensen.";
    public static string ProductWishNew => "Nieuwe wens";
    public static string ProductWishNamePlaceholder => "Welk product? Bijv. Club-Mate";
    public static string ProductWishNotePlaceholder => "Toelichting (optioneel)";
    public static string ProductWishAdd => "Wens toevoegen";
    public static string ProductWishAdded => "Wens toegevoegd";
    public static string ProductWishAddFailed => "Wens niet toegevoegd";
    public static string ProductWishActionFailed => "Dat is niet gelukt. Probeer het opnieuw.";
    public static string ProductWishNameTooLongFormat => "Houd de naam kort: hooguit {0} tekens.";
    /// <summary>"Door Anna S · za 12 dec".</summary>
    public static string ProductWishByFormat => "Door {0} · {1}";
    public static string ProductWishAddedOn => "toegevoegd";
    public static string ProductWishDeclinedOn => "afgewezen";
    /// <summary>Screen readers: "Club-Mate, 5 stemmen, jij stemde".</summary>
    public static string ProductWishDescriptionFormat => "{0}, {1} stemmen{2}";
    public static string ProductWishYouVoted => ", jij stemde";
    public static string ProductWishVote => "Stemmen";
    public static string ProductWishActions => "Opties";
    public static string ProductWishMarkAdded => "Toegevoegd aan de bar";
    public static string ProductWishMarkDeclined => "Afwijzen";
    public static string ProductWishReopen => "Heropenen";
    public static string ProductWishStatusSaved => "Status opgeslagen";
    public static string ProductWishDelete => "Wens verwijderen";
    public static string ProductWishDeleteConfirmFormat => "\"{0}\" en alle stemmen erop verwijderen?";

    // Birthdays on the "Vandaag" strip
    public static string BirthdayToday => "Jarig vandaag";
    public static string BirthdayYou => "Gefeliciteerd met je verjaardag!";
    public static string BirthdayYouAnd(string names) => $"Gefeliciteerd, jij en {names}!";
    public static string BirthdayCongrats(string names) => $"Gefeliciteerd, {names}!";
}
