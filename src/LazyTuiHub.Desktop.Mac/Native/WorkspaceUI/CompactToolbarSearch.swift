import SwiftUI

struct CompactToolbarSearch: NSViewRepresentable {
    let expanded: Bool
    let expandedWidth: CGFloat

    func makeNSView(context: Context) -> ToolbarObserver { ToolbarObserver() }
    func updateNSView(_ view: ToolbarObserver, context: Context) {
        context.animate { view.update(expanded: expanded, width: expandedWidth) }
    }

    final class ToolbarObserver: NSView {
        private var restingWidth: NSLayoutConstraint?
        private var preferredWidth: CGFloat = 36

        private var expandedWidth: CGFloat = 240
        func update(expanded: Bool, width: CGFloat) {
            expandedWidth = width
            preferredWidth = expanded ? width : 36
            syncItem()
            searchItem()?.searchField.superview?.layoutSubtreeIfNeeded()
        }

        private func searchItem() -> NSSearchToolbarItem? {
            window?.toolbar?.items.compactMap { $0 as? NSSearchToolbarItem }.first
        }

        private func syncItem() {
            if let item = searchItem() { attach(item) }
        }

        override func layout() {
            super.layout()
            syncItem()
        }

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            NotificationCenter.default.removeObserver(self, name: NSToolbar.willAddItemNotification, object: nil)
            restingWidth?.isActive = false
            restingWidth = nil
            guard window != nil else { return }
            NotificationCenter.default.addObserver(
                self, selector: #selector(willAddItem(_:)),
                name: NSToolbar.willAddItemNotification, object: nil)
            DispatchQueue.main.async { [weak self] in self?.syncItem() }
        }

        @objc private func willAddItem(_ note: Notification) {
            guard let toolbar = note.object as? NSToolbar, toolbar === window?.toolbar,
                let item = note.userInfo?[NSToolbarUserInfoKey.itemKey] as? NSSearchToolbarItem
            else { return }
            attach(item)
            DispatchQueue.main.async { [weak self] in self?.syncItem() }
        }

        private func attach(_ item: NSSearchToolbarItem) {
            let field = item.searchField
            if item.preferredWidthForSearchField != expandedWidth {
                item.preferredWidthForSearchField = expandedWidth
            }
            if restingWidth?.constant != preferredWidth { restingWidth?.constant = preferredWidth }
            guard restingWidth?.firstItem !== field else { return }
            restingWidth?.isActive = false
            let constraint = field.widthAnchor.constraint(equalToConstant: preferredWidth)
            constraint.priority = .defaultLow
            constraint.isActive = true
            restingWidth = constraint
        }
    }
}
