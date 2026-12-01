import SwiftUI

enum WorkspaceSurfaceKind: Equatable {
    case reader
    case games
    case generic

    init(presentation: String?) {
        switch presentation {
        case "stream": self = .reader
        case "shelf": self = .games
        default: self = .generic
        }
    }
}

struct WorkspaceLayout: Equatable {
    let kind: WorkspaceSurfaceKind
    let width: CGFloat
    let inspectorVisible: Bool
    let isOnboarding: Bool
    let isPushed: Bool

    var isCompact: Bool {
        switch kind {
        case .games: width < 760
        case .reader, .generic: width < 720
        }
    }

    var shouldAutoCollapseSidebar: Bool {
        switch kind {
        case .reader: width < 980
        case .games: width < (inspectorVisible ? 960 : 760)
        case .generic: width < 960
        }
    }

    var showsReaderSplit: Bool {
        kind == .reader && !isCompact && !isOnboarding
    }

    var isPushedDetail: Bool {
        isCompact && isPushed
    }

    var showsGameInspector: Bool {
        kind == .games && !isCompact
    }

    var articleListIdealWidth: CGFloat {
        width < 980 ? 292 : 310
    }

    var articleListMaxWidth: CGFloat {
        width < 980 ? 300 : 380
    }

    var readingHorizontalPadding: CGFloat {
        if width >= 980 { return 32 }
        if width >= 720 { return 28 }
        return 24
    }

    var expandedSearchWidth: CGFloat {
        min(240, max(160, width - 340))
    }
}

enum TimestampFormatting {
    static func parse(_ value: String?) -> Date? {
        guard let value else { return nil }
        return (try? Date.ISO8601FormatStyle(includingFractionalSeconds: true).parse(value))
            ?? (try? Date.ISO8601FormatStyle().parse(value))
    }

    static func listLabel(for date: Date, relativeTo now: Date = .now) -> String {
        let elapsed = now.timeIntervalSince(date)
        if elapsed < 0 {
            return date.formatted(.dateTime.month(.abbreviated).day())
        }
        if elapsed < 60 {
            return "Just now"
        }
        if elapsed < 12 * 3600 {
            return date.formatted(.relative(presentation: .numeric, unitsStyle: .abbreviated))
        }
        if Calendar.current.isDateInYesterday(date) {
            return "Yesterday"
        }
        if elapsed < 48 * 3600 {
            return date.formatted(.relative(presentation: .numeric, unitsStyle: .abbreviated))
        }
        if Calendar.current.isDate(date, equalTo: now, toGranularity: .year) {
            return date.formatted(.dateTime.month(.abbreviated).day())
        }
        return date.formatted(.dateTime.year().month(.abbreviated).day())
    }

    static func detailLabel(for date: Date) -> String {
        date.formatted(date: .abbreviated, time: .shortened)
    }

    static func relativeNamed(for date: Date) -> String {
        date.formatted(.relative(presentation: .named))
    }
}

struct WindowMetrics: NSViewRepresentable {
    let resize: (CGFloat) -> Void
    func makeNSView(context: Context) -> Observer { Observer(resize: resize) }
    func updateNSView(_ view: Observer, context: Context) {}

    final class Observer: NSView {
        let resize: (CGFloat) -> Void
        init(resize: @escaping (CGFloat) -> Void) {
            self.resize = resize
            super.init(frame: .zero)
        }
        required init?(coder: NSCoder) { nil }
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            NotificationCenter.default.removeObserver(self)
            if let window {
                NotificationCenter.default.addObserver(
                    self, selector: #selector(measure), name: NSWindow.didResizeNotification, object: window)
                DispatchQueue.main.async { [weak self] in self?.measure() }
            }
        }
        @objc private func measure() {
            if let window { resize(window.frame.width) }
        }
    }
}
