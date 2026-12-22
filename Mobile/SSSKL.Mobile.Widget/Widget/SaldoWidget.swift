import SwiftUI
import WidgetKit
import SSSKLWidgetCore

/// The home-screen widget: your saldo, the next event you said yes to and when the app last wrote them. Like the
/// Android widget (Platforms/Android/SaldoWidgetProvider) it does no network calls: it reads the snapshot the app
/// writes into the App Group (Services/HomeWidget) and the app reloads it after every write. A tap opens Mijn
/// saldo, a tap on the event the event (medium size); signed out it asks to sign in in the app.
@main
struct SSSKLWidgets: WidgetBundle {
    var body: some Widget {
        SaldoWidget()
    }
}

struct SaldoWidget: Widget {
    var body: some WidgetConfiguration {
        StaticConfiguration(kind: "SaldoWidget", provider: SaldoProvider()) { entry in
            SaldoWidgetView(entry: entry)
        }
        .configurationDisplayName(WidgetTexts.displayName)
        .description(WidgetTexts.description)
        .supportedFamilies([.systemSmall, .systemMedium])
    }
}

struct SaldoEntry: TimelineEntry {
    let date: Date
    /// nil: signed out.
    let content: WidgetContent?
}

struct SaldoProvider: TimelineProvider {
    /// The widget gallery's preview (the Android widget's preview layout shows the same).
    func placeholder(in context: Context) -> SaldoEntry {
        SaldoEntry(date: Date(), content: WidgetContent(
            saldo: "€ 12,50", eventTitle: "Kampvuuravond", eventDate: "za 14 nov, 20:00",
            updated: WidgetTexts.updated("14:03"), eventPath: nil))
    }

    func getSnapshot(in context: Context, completion: @escaping (SaldoEntry) -> Void) {
        let snapshot = WidgetSnapshot.load()
        completion(snapshot == nil && context.isPreview ? placeholder(in: context) : entry(snapshot, at: Date()))
    }

    /// Entries for now, the moment the event ends (it drops off) and local midnight ("bijgewerkt" gets a date).
    /// The app reloads the timeline after every write; WidgetKit asks again after an hour.
    func getTimeline(in context: Context, completion: @escaping (Timeline<SaldoEntry>) -> Void) {
        let now = Date()
        let snapshot = WidgetSnapshot.load()
        var dates = [now]
        if let end = snapshot?.nextEvent?.end, end > now {
            dates.append(end.addingTimeInterval(1))
        }
        dates.append(DutchFormat(timeZone: .current).nextMidnight(after: now))
        let entries = dates.sorted().map { entry(snapshot, at: $0) }
        completion(Timeline(entries: entries, policy: .after(now.addingTimeInterval(3600))))
    }

    private func entry(_ snapshot: WidgetSnapshot?, at date: Date) -> SaldoEntry {
        SaldoEntry(date: date, content: WidgetContent.make(snapshot, now: date))
    }
}

/// The app's surface and text colours (Resources/Styles/Colors.xaml), as the Android widget uses them.
enum WidgetColors {
    static let background = dynamic(light: 0xFFFFFF, dark: 0x18181B)
    static let text = dynamic(light: 0x0F172A, dark: 0xFFFFFF)
    static let muted = dynamic(light: 0x64748B, dark: 0xA1A1AA)
    static let accent = dynamic(light: 0x047857, dark: 0x34D399)

    private static func dynamic(light: UInt32, dark: UInt32) -> Color {
        Color(UIColor { traits in
            let rgb = traits.userInterfaceStyle == .dark ? dark : light
            return UIColor(red: CGFloat((rgb >> 16) & 0xFF) / 255, green: CGFloat((rgb >> 8) & 0xFF) / 255,
                           blue: CGFloat(rgb & 0xFF) / 255, alpha: 1)
        })
    }
}

struct SaldoWidgetView: View {
    let entry: SaldoEntry
    @Environment(\.widgetFamily) private var family

    var body: some View {
        Group {
            if let content = entry.content {
                signedIn(content)
            } else {
                Text(WidgetTexts.signedOut)
                    .font(.subheadline)
                    .foregroundColor(WidgetColors.text)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                    .widgetURL(WidgetLinks.url(for: nil))
            }
        }
        .widgetBackground(WidgetColors.background)
    }

    private func signedIn(_ content: WidgetContent) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            HStack(alignment: .firstTextBaseline) {
                Text(WidgetTexts.saldo)
                    .font(.caption.bold())
                    .foregroundColor(WidgetColors.accent)
                Spacer(minLength: 4)
                Text(content.updated)
                    .font(.caption2)
                    .foregroundColor(WidgetColors.muted)
            }
            .lineLimit(1)
            Text(content.saldo)
                .font(.title2.bold())
                .foregroundColor(WidgetColors.text)
                .lineLimit(1)
                .minimumScaleFactor(0.6)
            Spacer(minLength: 6)
            eventRow(content)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .widgetURL(WidgetLinks.url(for: WidgetLinks.saldoPath))
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(content.accessibleText)
    }

    @ViewBuilder
    private func eventRow(_ content: WidgetContent) -> some View {
        let row = VStack(alignment: .leading, spacing: 1) {
            Text(WidgetTexts.nextEvent)
                .font(.caption2)
                .foregroundColor(WidgetColors.muted)
            Text(content.eventTitle ?? WidgetTexts.noEvent)
                .font(.subheadline)
                .foregroundColor(WidgetColors.text)
            if let date = content.eventDate {
                Text(date)
                    .font(.caption)
                    .foregroundColor(WidgetColors.muted)
            }
        }
        .lineLimit(1)
        .frame(maxWidth: .infinity, alignment: .leading)

        // Small widgets have one tap target (Mijn saldo); medium ones open the event (or the events list).
        if family == .systemSmall {
            row
        } else {
            Link(destination: WidgetLinks.url(for: content.eventPath ?? WidgetLinks.eventsPath)) { row }
        }
    }
}

private extension View {
    /// iOS 17 draws the background with `containerBackground` (and adds its own margins); before that, a padded
    /// background colour.
    @ViewBuilder
    func widgetBackground(_ color: Color) -> some View {
        if #available(iOSApplicationExtension 17.0, *) {
            containerBackground(color, for: .widget)
        } else {
            padding().background(color)
        }
    }
}
