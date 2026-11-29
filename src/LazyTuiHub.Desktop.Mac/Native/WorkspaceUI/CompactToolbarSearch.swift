import SwiftUI

struct CompactToolbarSearch: NSViewRepresentable {
    let hasQuery: Bool

    func makeNSView(context: Context) -> ToolbarObserver { ToolbarObserver() }
    func updateNSView(_ view: ToolbarObserver, context: Context) { view.hasQuery = hasQuery }

    final class ToolbarObserver: NSView {
        private var restingWidth: NSLayoutConstraint?
        private weak var searchItem: NSSearchToolbarItem?
        private var preferredWidth: CGFloat { hasQuery ? searchItem?.preferredWidthForSearchField ?? 0 : 0 }
        var hasQuery = false {
            didSet {
                if hasQuery != oldValue { restingWidth?.constant = preferredWidth }
            }
        }

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            let notifications = NotificationCenter.default
            notifications.removeObserver(self, name: NSToolbar.willAddItemNotification, object: nil)
            restingWidth?.isActive = false
            restingWidth = nil
            searchItem = nil
            guard let window else { return }
            notifications.addObserver(
                self, selector: #selector(willAddItem(_:)),
                name: NSToolbar.willAddItemNotification, object: nil)
            if let item = window.toolbar?.items.compactMap({ $0 as? NSSearchToolbarItem }).first {
                preferCompactWidth(for: item)
            }
        }

        @objc private func willAddItem(_ notification: Notification) {
            guard let toolbar = notification.object as? NSToolbar, toolbar === window?.toolbar,
                let item = notification.userInfo?[NSToolbarUserInfoKey.itemKey] as? NSSearchToolbarItem
            else { return }
            preferCompactWidth(for: item)
        }

        private func preferCompactWidth(for item: NSSearchToolbarItem) {
            let field = item.searchField
            guard restingWidth?.firstItem !== field else { return }
            restingWidth?.isActive = false
            searchItem = item
            // AppKit's button minimum and focused width take precedence over this resting size.
            let width = field.widthAnchor.constraint(equalToConstant: preferredWidth)
            width.priority = .defaultLow
            width.isActive = true
            restingWidth = width
        }
    }
}
