import Foundation

/// The widget's texts (Dutch, like Presentation's `Localization/Texts`) and the pages its taps open. Mirrors
/// Presentation's `Widgets/HomeWidgetView` and the Android widget (Platforms/Android/SaldoWidgetProvider).
public enum WidgetTexts {
    public static let saldo = "Saldo"
    public static let nextEvent = "Volgend evenement"
    public static let noEvent = "Geen evenement waar je bij bent"
    public static let signedOut = "Log in in de app"
    public static let displayName = "SSSKL saldo"
    public static let description = "Je saldo en het volgende evenement waar je bij bent"

    public static func updated(_ time: String) -> String { "bijgewerkt \(time)" }
}

/// Pages the widget's taps open, as the app's SPA routes (Core's `Navigation/NativeRoutes`).
public enum WidgetLinks {
    /// A tap on the widget (outside the event): Mijn saldo.
    public static let saldoPath = "orders/saldo"
    /// The event row without an event: the events list.
    public static let eventsPath = "events"
    /// The app's URL scheme (Info.plist `CFBundleURLTypes`); Core's `LaunchActions.UrlScheme`.
    public static let scheme = "nl.scoutingwilo.ssskl"

    /// `nl.scoutingwilo.ssskl://open?path=<path>`: the app hands the path to Core's `LaunchActions`.
    public static func url(for path: String?) -> URL {
        var components = URLComponents()
        components.scheme = scheme
        components.host = "open"
        if let path {
            components.queryItems = [URLQueryItem(name: "path", value: path)]
        }
        return components.url!
    }
}

/// What the widget shows for a snapshot; nil content means signed out.
public struct WidgetContent: Equatable {
    public let saldo: String
    public let eventTitle: String?
    public let eventDate: String?
    public let updated: String
    public let eventPath: String?

    public init(saldo: String, eventTitle: String?, eventDate: String?, updated: String, eventPath: String?) {
        self.saldo = saldo
        self.eventTitle = eventTitle
        self.eventDate = eventDate
        self.updated = updated
        self.eventPath = eventPath
    }

    public var hasEvent: Bool { eventTitle != nil }

    /// For VoiceOver: the whole widget in one sentence (Presentation's `HomeWidgetContent.AccessibleText`).
    public var accessibleText: String {
        let event = hasEvent ? "\(WidgetTexts.nextEvent): \(eventTitle!), \(eventDate ?? "")" : WidgetTexts.noEvent
        return ["\(WidgetTexts.saldo) \(saldo)", event, updated].joined(separator: ". ")
    }

    /// The texts for a stored snapshot at `now`; an event that has ended meanwhile is left out.
    public static func make(_ snapshot: WidgetSnapshot?, now: Date, timeZone: TimeZone = .current) -> WidgetContent? {
        guard let snapshot else { return nil }
        let format = DutchFormat(timeZone: timeZone)
        let next = snapshot.nextEvent.flatMap { $0.end >= now ? $0 : nil }
        return WidgetContent(
            saldo: format.money(snapshot.saldo),
            eventTitle: next?.title,
            eventDate: next.map { format.weekdayDateTime($0.start) },
            updated: WidgetTexts.updated(format.timeOrDayTime(snapshot.updated, now: now)),
            eventPath: next?.path)
    }
}

/// Dutch formatting exactly as .NET's nl-NL culture does it in Presentation's `ViewModels/Display` (Apple's own
/// nl_NL formats differ: "nov." with a dot, "€ -3,20" vs "-€ 3,20"), so the widget matches the app's pages.
public struct DutchFormat {
    static let months = ["jan", "feb", "mrt", "apr", "mei", "jun", "jul", "aug", "sep", "okt", "nov", "dec"]
    static let weekdays = ["zo", "ma", "di", "wo", "do", "vr", "za"]

    private let calendar: Calendar

    public init(timeZone: TimeZone) {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = timeZone
        self.calendar = calendar
    }

    /// "€ 1.234,50", "€ -3,20" (.NET "C" in nl-NL).
    public func money(_ value: Decimal) -> String {
        var rounded = Decimal()
        var input = value
        NSDecimalRound(&rounded, &input, 2, .bankers)
        let negative = rounded < 0
        let cents = (abs(rounded) * 100) as NSDecimalNumber
        let text = cents.stringValue // whole cents
        let padded = String(repeating: "0", count: max(0, 3 - text.count)) + text
        let whole = String(padded.dropLast(2))
        let fraction = String(padded.suffix(2))
        var grouped = ""
        for (index, digit) in whole.reversed().enumerated() {
            if index > 0 && index % 3 == 0 { grouped.append(".") }
            grouped.append(digit)
        }
        return "€ \(negative ? "-" : "")\(String(grouped.reversed())),\(fraction)"
    }

    /// "za 14 nov, 20:00"
    public func weekdayDateTime(_ date: Date) -> String {
        let c = calendar.dateComponents([.weekday, .day, .month, .hour, .minute], from: date)
        return "\(Self.weekdays[c.weekday! - 1]) \(c.day!) \(Self.months[c.month! - 1]), \(time(c))"
    }

    /// "14:03" on the same (local) day as `now`, otherwise "11 nov, 14:03".
    public func timeOrDayTime(_ date: Date, now: Date) -> String {
        let c = calendar.dateComponents([.day, .month, .hour, .minute], from: date)
        if calendar.isDate(date, inSameDayAs: now) {
            return time(c)
        }
        return "\(c.day!) \(Self.months[c.month! - 1]), \(time(c))"
    }

    /// The start of the (local) day after `date`: when "bijgewerkt 14:03" turns into a date.
    public func nextMidnight(after date: Date) -> Date {
        calendar.nextDate(after: date, matching: DateComponents(hour: 0, minute: 0, second: 0), matchingPolicy: .nextTime)
            ?? date.addingTimeInterval(24 * 3600)
    }

    private func time(_ c: DateComponents) -> String {
        String(format: "%02d:%02d", c.hour!, c.minute!)
    }
}
