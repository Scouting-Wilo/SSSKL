import Foundation

/// The App Group the app and the widget share. The app writes the snapshot into its `UserDefaults` suite
/// (Services/HomeWidget in SSSKL.Mobile); the widget only reads it. Keep in step with `HomeWidget.AppGroup`.
public let sssklAppGroup = "group.nl.scoutingwilo.ssskl"

/// The next event you said yes to (times are UTC instants).
public struct WidgetEvent: Equatable {
    public let id: UUID
    public let title: String
    public let start: Date
    public let end: Date

    public init(id: UUID, title: String, start: Date, end: Date) {
        self.id = id
        self.title = title
        self.start = start
        self.end = end
    }

    /// The event's page in the app (a tap on it in the widget).
    public var path: String { "events/\(id.uuidString.lowercased())" }
}

/// What the app last wrote for the widget: Core's `HomeWidgetSnapshot` (SSSKL.Mobile.Core/Widgets), read back from
/// the strings of `ToEntries()`. Keys and formats must stay in step with it.
public struct WidgetSnapshot: Equatable {
    public static let saldoKey = "saldo"
    public static let updatedKey = "updated"
    public static let eventIdKey = "event_id"
    public static let eventTitleKey = "event_title"
    public static let eventStartKey = "event_start"
    public static let eventEndKey = "event_end"

    /// Every key the app writes (it removes them all on sign-out).
    public static let allKeys = [saldoKey, updatedKey, eventIdKey, eventTitleKey, eventStartKey, eventEndKey]

    public let saldo: Decimal
    public let updated: Date
    public let nextEvent: WidgetEvent?

    public init(saldo: Decimal, updated: Date, nextEvent: WidgetEvent?) {
        self.saldo = saldo
        self.updated = updated
        self.nextEvent = nextEvent
    }

    /// Reads what the app wrote; nil when nothing (or something unreadable) is stored: signed out.
    public static func read(_ get: (String) -> String?) -> WidgetSnapshot? {
        guard let saldoText = get(saldoKey),
              let saldo = Decimal(string: saldoText, locale: Locale(identifier: "en_US_POSIX")),
              let updated = date(fromTicks: get(updatedKey)) else {
            return nil
        }
        var next: WidgetEvent?
        if let idText = get(eventIdKey), let id = UUID(uuidString: idText),
           let title = get(eventTitleKey),
           let start = date(fromTicks: get(eventStartKey)),
           let end = date(fromTicks: get(eventEndKey)) {
            next = WidgetEvent(id: id, title: title, start: start, end: end)
        }
        return WidgetSnapshot(saldo: saldo, updated: updated, nextEvent: next)
    }

    /// Reads the snapshot from the App Group's defaults.
    public static func load(from defaults: UserDefaults? = UserDefaults(suiteName: sssklAppGroup)) -> WidgetSnapshot? {
        guard let defaults else { return nil }
        return read { defaults.string(forKey: $0) }
    }

    /// .NET ticks (100 ns since 0001-01-01 UTC) between 0001-01-01 and 1970-01-01.
    static let unixEpochTicks: Int64 = 621_355_968_000_000_000

    /// A UTC instant written as .NET ticks (`DateTime.Ticks` of a UTC time); nil when unreadable.
    public static func date(fromTicks text: String?) -> Date? {
        guard let text, let ticks = Int64(text), ticks >= 0 else { return nil }
        return Date(timeIntervalSince1970: Double(ticks - unixEpochTicks) / 10_000_000)
    }
}
