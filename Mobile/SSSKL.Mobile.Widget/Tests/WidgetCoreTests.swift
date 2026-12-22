import XCTest
@testable import SSSKLWidgetCore

final class WidgetSnapshotTests: XCTestCase {
    /// 2026-11-14 19:00:00 UTC as .NET ticks.
    private let startTicks = "639302796000000000"

    private func entries(_ extra: [String: String] = [:]) -> [String: String] {
        ["saldo": "12.5", "updated": "639302796000000000"].merging(extra) { $1 }
    }

    func testReadsWhatTheAppWrites() throws {
        let id = UUID()
        let values = entries([
            "event_id": id.uuidString.lowercased(), "event_title": "Kampvuuravond",
            "event_start": startTicks, "event_end": "639302868000000000",
        ])
        let snapshot = try XCTUnwrap(WidgetSnapshot.read { values[$0] })
        XCTAssertEqual(snapshot.saldo, Decimal(string: "12.5"))
        XCTAssertEqual(snapshot.updated, ISO8601DateFormatter().date(from: "2026-11-14T19:00:00Z"))
        XCTAssertEqual(snapshot.nextEvent?.title, "Kampvuuravond")
        XCTAssertEqual(snapshot.nextEvent?.end, ISO8601DateFormatter().date(from: "2026-11-14T21:00:00Z"))
        XCTAssertEqual(snapshot.nextEvent?.path, "events/\(id.uuidString.lowercased())")
    }

    func testNothingStoredIsSignedOut() {
        XCTAssertNil(WidgetSnapshot.read { _ in nil })
        XCTAssertNil(WidgetSnapshot.read { ["saldo": "x", "updated": "1"][$0] })
    }

    func testAnIncompleteEventIsLeftOut() throws {
        let values = entries(["event_id": UUID().uuidString, "event_title": "Kamp"])
        XCTAssertNil(try XCTUnwrap(WidgetSnapshot.read { values[$0] }).nextEvent)
    }
}

final class WidgetContentTests: XCTestCase {
    private let amsterdam = TimeZone(identifier: "Europe/Amsterdam")!
    private let iso = ISO8601DateFormatter()

    func testMoneyMatchesDotNetDutchCurrency() {
        let format = DutchFormat(timeZone: amsterdam)
        XCTAssertEqual(format.money(Decimal(string: "12.5")!), "€ 12,50")
        XCTAssertEqual(format.money(Decimal(string: "-3.2")!), "€ -3,20")
        XCTAssertEqual(format.money(Decimal(string: "1234.5")!), "€ 1.234,50")
        XCTAssertEqual(format.money(Decimal(string: "1234567.891")!), "€ 1.234.567,89")
        XCTAssertEqual(format.money(0), "€ 0,00")
        XCTAssertEqual(format.money(Decimal(string: "0.05")!), "€ 0,05")
    }

    func testDatesAreLocalAndDutch() {
        let format = DutchFormat(timeZone: amsterdam)
        let start = iso.date(from: "2026-11-14T19:00:00Z")!
        XCTAssertEqual(format.weekdayDateTime(start), "za 14 nov, 20:00")
        XCTAssertEqual(format.timeOrDayTime(start, now: iso.date(from: "2026-11-14T22:00:00Z")!), "20:00")
        XCTAssertEqual(format.timeOrDayTime(start, now: iso.date(from: "2026-11-15T09:00:00Z")!), "14 nov, 20:00")
        XCTAssertEqual(format.nextMidnight(after: start), iso.date(from: "2026-11-14T23:00:00Z"))
    }

    func testContentLeavesOutAnEndedEvent() throws {
        let event = WidgetEvent(id: UUID(), title: "Kamp", start: iso.date(from: "2026-11-14T19:00:00Z")!,
                                end: iso.date(from: "2026-11-14T21:00:00Z")!)
        let snapshot = WidgetSnapshot(saldo: 5, updated: iso.date(from: "2026-11-14T18:00:00Z")!, nextEvent: event)

        let during = try XCTUnwrap(WidgetContent.make(snapshot, now: iso.date(from: "2026-11-14T20:00:00Z")!, timeZone: amsterdam))
        XCTAssertEqual(during.eventTitle, "Kamp")
        XCTAssertEqual(during.eventDate, "za 14 nov, 20:00")
        XCTAssertEqual(during.updated, "bijgewerkt 19:00")
        XCTAssertEqual(during.accessibleText, "Saldo € 5,00. Volgend evenement: Kamp, za 14 nov, 20:00. bijgewerkt 19:00")

        let after = try XCTUnwrap(WidgetContent.make(snapshot, now: iso.date(from: "2026-11-14T21:00:01Z")!, timeZone: amsterdam))
        XCTAssertNil(after.eventTitle)
        XCTAssertNil(after.eventPath)
        XCTAssertEqual(after.accessibleText, "Saldo € 5,00. Geen evenement waar je bij bent. bijgewerkt 19:00")
    }

    func testSignedOutHasNoContent() {
        XCTAssertNil(WidgetContent.make(nil, now: Date()))
    }

    func testLinksOpenTheAppWithTheRoute() {
        XCTAssertEqual(WidgetLinks.url(for: "orders/saldo").absoluteString, "nl.scoutingwilo.ssskl://open?path=orders/saldo")
        XCTAssertEqual(WidgetLinks.url(for: nil).absoluteString, "nl.scoutingwilo.ssskl://open")
    }
}
