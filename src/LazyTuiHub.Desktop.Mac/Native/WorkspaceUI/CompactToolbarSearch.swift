import SwiftUI

struct CompactToolbarSearch: NSViewRepresentable, Animatable {
    nonisolated var width: CGFloat
    nonisolated var animatableData: CGFloat {
        get { width }
        set { width = newValue }
    }
    init(expanded: Bool, windowWidth: CGFloat) { width = expanded ? min(240, max(160, windowWidth - 360)) : 36 }

    func makeNSView(context: Context) -> ToolbarObserver { ToolbarObserver() }
    func updateNSView(_ view: ToolbarObserver, context: Context) {
        view.update(width: width)
    }

    final class ToolbarObserver: NSView {
        private var restingWidth: NSLayoutConstraint?
        private var preferredWidth: CGFloat = 36

        func update(width: CGFloat) {
            preferredWidth = width
            if let item = window?.toolbar?.items.compactMap({ $0 as? NSSearchToolbarItem }).first { attach(item) }
        }
        private func syncItem() {
            if let sidebar = window?.toolbar?.items.first(where: { $0.itemIdentifier == .toggleSidebar }),
                sidebar.visibilityPriority != .high
            {
                sidebar.visibilityPriority = .high
            }
            if let item = window?.toolbar?.items.compactMap({ $0 as? NSSearchToolbarItem }).first { attach(item) }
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
            if item.preferredWidthForSearchField != preferredWidth {
                item.preferredWidthForSearchField = preferredWidth
            }
            if restingWidth?.constant != preferredWidth { restingWidth?.constant = preferredWidth }
            guard restingWidth?.firstItem !== field else { return }
            restingWidth?.isActive = false
            let width = field.widthAnchor.constraint(equalToConstant: preferredWidth)
            // Allow the toolbar to compress the search field when the other controls need space.
            width.priority = NSLayoutConstraint.Priority(999)
            width.isActive = true
            restingWidth = width
        }
    }
}
