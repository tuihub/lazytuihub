import SwiftUI

struct GameShelf: NSViewRepresentable {
    let workspace: WorkspaceSession
    let activate: () -> Void

    func sizeThatFits(_ proposal: ProposedViewSize, nsView: ShelfScroller, context: Context) -> CGSize? {
        proposal.replacingUnspecifiedDimensions(by: .zero)
    }

    func makeCoordinator() -> Coordinator { Coordinator(self) }

    func makeNSView(context: Context) -> ShelfScroller {
        let scroller = ShelfScroller()
        let grid = scroller.grid
        grid.dataSource = context.coordinator
        grid.delegate = context.coordinator
        grid.register(ShelfCell.self, forItemWithIdentifier: ShelfCell.identifier)
        grid.open = { [weak coordinator = context.coordinator, weak scroller] in
            guard let parent = coordinator?.parent, let scroller else { return }
            parent.workspace.shelfOffset = scroller.contentView.bounds.minY
            parent.activate()
        }
        if let offset = workspace.shelfOffset {
            scroller.restore = { [weak workspace] scroll, window in
                workspace?.shelfOffset = nil
                scroll.contentView.scroll(to: CGPoint(x: 0, y: offset))
                scroll.reflectScrolledClipView(scroll.contentView)
                window.makeFirstResponder(scroll.grid)
            }
        }
        return scroller
    }

    func updateNSView(_ scroll: ShelfScroller, context: Context) {
        let data = context.coordinator
        data.parent = self
        let rows = workspace.visibleRows
        let changed = data.rows != rows || data.query != workspace.search
        if changed {
            data.rows = rows
            data.query = workspace.search
            scroll.grid.reloadData()
        }
        if changed || data.selection != workspace.selectedItem {
            data.selection = workspace.selectedItem
            scroll.grid.selectionIndexPaths = Set(
                rows.indices.filter { rows[$0].id == workspace.selectedItem }.map {
                    IndexPath(item: $0, section: 0)
                }
            )
        }

    }

    @MainActor final class Coordinator: NSObject, NSCollectionViewDataSource, NSCollectionViewDelegate {
        var parent: GameShelf
        var rows: [Item] = []
        var query = ""
        var selection: String?

        init(_ parent: GameShelf) { self.parent = parent }

        func collectionView(_ collectionView: NSCollectionView, numberOfItemsInSection section: Int) -> Int {
            rows.count
        }

        func collectionView(_ collectionView: NSCollectionView, itemForRepresentedObjectAt path: IndexPath)
            -> NSCollectionViewItem
        {
            let cell = collectionView.makeItem(withIdentifier: ShelfCell.identifier, for: path)
            (cell as? ShelfCell)?.configure(rows[path.item], query: query)
            return cell
        }

        func collectionView(_ collectionView: NSCollectionView, didSelectItemsAt paths: Set<IndexPath>) {
            guard let path = paths.first, rows.indices.contains(path.item) else { return }
            parent.workspace.select([rows[path.item].id])
        }
    }

    final class ShelfScroller: NSScrollView {
        let grid = ShelfGrid()
        let flow = PosterLayout()

        var restore: ((ShelfScroller, NSWindow) -> Void)?

        override func layout() {
            super.layout()
            guard let restore, let window, !grid.selectionIndexPaths.isEmpty, flow.collectionViewContentSize.height > 0
            else { return }
            self.restore = nil
            restore(self, window)
        }

        init() {
            super.init(frame: .zero)
            drawsBackground = false
            hasVerticalScroller = true
            autohidesScrollers = true
            contentInsets = .init()
            grid.collectionViewLayout = flow
            grid.isSelectable = true
            grid.backgroundColors = [.clear]
            grid.setAccessibilityLabel("Game shelf")
            documentView = grid
        }

        required init?(coder: NSCoder) { nil }
    }

    final class PosterLayout: NSCollectionViewLayout {
        private let ringPadding: CGFloat = 3
        private let columnSpacing: CGFloat = 18
        private let rowSpacing: CGFloat = 24
        private(set) var columns = 1
        private var cardWidth: CGFloat = 162
        private var left: CGFloat = 20
        private var width: CGFloat = 0
        private var count = 0

        private var itemWidth: CGFloat { cardWidth + ringPadding * 2 }
        private var itemHeight: CGFloat { ceil(1.5 * cardWidth) + ringPadding * 2 + 57 }
        private var strideX: CGFloat { cardWidth + columnSpacing }
        private var strideY: CGFloat { itemHeight + rowSpacing - ringPadding * 2 }

        override func prepare() {
            super.prepare()
            guard let grid = collectionView else { return }
            width = grid.enclosingScrollView?.contentSize.width ?? grid.bounds.width
            count = grid.numberOfSections > 0 ? grid.numberOfItems(inSection: 0) : 0
            let outer = grid.enclosingScrollView?.bounds.width ?? width
            let targetMargin: CGFloat = outer >= 760 ? 24 : 20
            let inset = max(10, targetMargin - (outer - width) / 2)
            let available = max(1, width - inset * 2)
            columns = max(1, Int((available + columnSpacing) / (156 + columnSpacing)))
            let rawCard = floor((available - CGFloat(columns - 1) * columnSpacing) / CGFloat(columns))
            cardWidth = min(196, max(140, rawCard))
            let totalWidth = CGFloat(columns) * cardWidth + CGFloat(columns - 1) * columnSpacing
            left = max(ringPadding, floor((width - totalWidth) / 2))
        }

        override func shouldInvalidateLayout(forBoundsChange bounds: NSRect) -> Bool {
            bounds.width != width
        }

        override var collectionViewContentSize: NSSize {
            let rows = (count + columns - 1) / columns
            return NSSize(width: width, height: rows > 0 ? 20 + CGFloat(rows) * strideY : 0)
        }

        override func layoutAttributesForItem(at path: IndexPath) -> NSCollectionViewLayoutAttributes? {
            guard path.item < count else { return nil }
            let attr = NSCollectionViewLayoutAttributes(forItemWith: path)
            attr.frame = NSRect(
                x: left - ringPadding + CGFloat(path.item % columns) * strideX,
                y: 20 - ringPadding + CGFloat(path.item / columns) * strideY,
                width: itemWidth,
                height: itemHeight
            )
            return attr
        }

        override func layoutAttributesForElements(in rect: NSRect) -> [NSCollectionViewLayoutAttributes] {
            let start = max(0, Int(floor((rect.minY - 20) / strideY)) * columns)
            let end = min(count, (max(0, Int(floor((rect.maxY - 20) / strideY))) + 1) * columns)
            guard start < end else { return [] }
            return (start..<end).compactMap { layoutAttributesForItem(at: IndexPath(item: $0, section: 0)) }
        }
    }

    final class ShelfGrid: NSCollectionView {
        var open: (() -> Void)?

        override func keyDown(with event: NSEvent) {
            guard let i = selectionIndexPaths.first?.item, let layout = collectionViewLayout as? PosterLayout else {
                super.keyDown(with: event)
                return
            }
            if event.keyCode == 36 || event.keyCode == 76 {
                open?()
                return
            }
            let delta: Int
            switch event.specialKey {
            case .leftArrow: delta = -1
            case .rightArrow: delta = 1
            case .upArrow: delta = -layout.columns
            case .downArrow: delta = layout.columns
            default:
                super.keyDown(with: event)
                return
            }
            guard (0..<numberOfItems(inSection: 0)).contains(i + delta) else { return }
            let paths: Set<IndexPath> = [IndexPath(item: i + delta, section: 0)]
            selectionIndexPaths = paths
            if let path = paths.first, let frame = layout.layoutAttributesForItem(at: path)?.frame {
                scrollToVisible(frame)
            }
            delegate?.collectionView?(self, didSelectItemsAt: paths)
        }

        override func mouseDown(with event: NSEvent) {
            let path = indexPathForItem(at: convert(event.locationInWindow, from: nil))
            super.mouseDown(with: event)
            if event.clickCount == 2, let path, selectionIndexPaths.contains(path) { open?() }
        }
    }

    @MainActor @Observable
    final class CellModel {
        var row: Item?
        var selected = false
        var query = ""
    }

    private struct ShelfCardView: View {
        let model: CellModel
        var body: some View {
            if let row = model.row {
                GameCard(row: row, selected: model.selected, query: model.query)
                    .accessibilityElement(children: .combine)
            }
        }
    }

    private final class ShelfCell: NSCollectionViewItem {
        static let identifier = NSUserInterfaceItemIdentifier("GameCover")
        private let model = CellModel()

        override func loadView() {
            view = NSHostingView(rootView: ShelfCardView(model: model))
        }

        override var isSelected: Bool {
            didSet { model.selected = isSelected }
        }

        func configure(_ row: Item, query: String) {
            model.row = row
            model.query = query
            model.selected = isSelected
            view.setAccessibilityLabel(row.title)
        }
    }
}
