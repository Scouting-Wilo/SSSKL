import Foundation
import WidgetKit

/// Lets the .NET app ask WidgetKit to redraw the widget. `WidgetCenter` is Swift-only and .NET for iOS has no
/// binding for it, so this framework exposes it to Objective-C: the app (Services/HomeWidget) sends
/// `+[SSSKLWidgetReloader reloadAll]` through the Objective-C runtime after it writes a new snapshot.
@objc(SSSKLWidgetReloader)
public final class WidgetReloader: NSObject {
    @objc public static func reloadAll() {
        WidgetCenter.shared.reloadAllTimelines()
    }
}
