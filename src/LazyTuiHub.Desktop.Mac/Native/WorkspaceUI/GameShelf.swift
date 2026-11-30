import SwiftUI

struct Cover: View {
    let row: Item
    var body: some View {
        Rectangle().fill(.quaternary).aspectRatio(2 / 3, contentMode: .fit)
            .overlay {
                WorkspaceArtwork(address: row.shelf?.artwork, fill: true) {
                    VStack(spacing: 8) {
                        Image(systemName: "gamecontroller").font(.title)
                        Text(row.title).font(.caption).multilineTextAlignment(.center).lineLimit(3)
                        if let evidence = row.shelf?.detection {
                            Text(evidence).font(.caption.weight(.medium)).foregroundStyle(.orange).lineLimit(2).padding(
                                .horizontal, 6
                            ).background(.orange.opacity(0.12), in: Capsule())
                        } else if !row.sources.isEmpty {
                            Text(row.sources).font(.caption2).lineLimit(1)
                        }
                    }.foregroundStyle(.secondary).padding(8)
                }
            }.clipShape(RoundedRectangle(cornerRadius: 6))
            .overlay { RoundedRectangle(cornerRadius: 6).strokeBorder(.primary.opacity(0.12)) }
    }
}

struct GameCard: View {
    let row: Item
    let selected: Bool
    let query: String
    private func caption(_ row: Item) -> String {
        if !query.isEmpty, !row.title.localizedCaseInsensitiveContains(query),
            let alias = row.shelf?.aliases?.first(where: { $0.localizedCaseInsensitiveContains(query) })
        {
            return "Alias: " + alias
        }
        return [
            row.subtitle, row.minutes >= 0 ? row.duration : nil, row.shelf?.needsMatch == true ? "Needs match" : nil,
        ]
        .compactMap { $0 }.joined(separator: " · ")
    }
    private func captionColor(_ row: Item) -> AnyShapeStyle {
        if !query.isEmpty && !row.title.localizedCaseInsensitiveContains(query) {
            return AnyShapeStyle(.tint)
        }
        if row.shelf?.needsMatch == true { return AnyShapeStyle(.orange) }
        return AnyShapeStyle(.secondary)
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            Cover(row: row).accessibilityHidden(true).overlay {
                if selected {
                    RoundedRectangle(cornerRadius: 7).strokeBorder(Color.accentColor, lineWidth: 3)
                }
            }
            VStack(alignment: .leading, spacing: 3) {
                Text(row.title).font(.headline).lineLimit(2)
                Text(caption(row)).font(.caption).lineLimit(1)
                    .foregroundStyle(captionColor(row))
            }.frame(minHeight: 50, alignment: .topLeading)
        }.frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }
}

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
                })
        }
        guard !rows.isEmpty, !data.initialized else { return }
        data.initialized = true
        if let y = workspace.shelfOffset {
            workspace.shelfOffset = nil
            DispatchQueue.main.async {
                scroll.layoutSubtreeIfNeeded()
                scroll.contentView.scroll(to: CGPoint(x: 0, y: y))
                scroll.reflectScrolledClipView(scroll.contentView)
                scroll.window?.makeFirstResponder(scroll.grid)
            }
        }
    }

    @MainActor final class Coordinator: NSObject, NSCollectionViewDataSource, NSCollectionViewDelegate {
        var parent: GameShelf
        var rows: [Item] = []
        var query = ""
        var selection: String?
        var initialized = false
        init(_ parent: GameShelf) { self.parent = parent }
        func collectionView(_ collectionView: NSCollectionView, numberOfItemsInSection section: Int) -> Int {
            rows.count
        }
        func collectionView(_ collectionView: NSCollectionView, itemForRepresentedObjectAt path: IndexPath)
            -> NSCollectionViewItem
        {
            let cell = collectionView.makeItem(withIdentifier: ShelfCell.identifier, for: path)
            (cell as? ShelfCell)?.configure(rows[path.item], query)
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
        private(set) var columns = 1
        private var cardWidth: CGFloat = 156
        private var left: CGFloat = 20
        private var width: CGFloat = 0
        private var count = 0
        private var height: CGFloat { ceil(1.5 * cardWidth) + 54 }
        private var strideY: CGFloat { height + 24 }

        override func prepare() {
            super.prepare()
            guard let grid = collectionView else { return }
            width = grid.enclosingScrollView?.contentSize.width ?? grid.bounds.width
            count = grid.numberOfSections > 0 ? grid.numberOfItems(inSection: 0) : 0
            // A non-overlay system scrollbar occupies part of the outer margin.
            let outer = grid.enclosingScrollView?.bounds.width ?? width
            let inset = max(0, 20 - (outer - width) / 2)
            let available = max(1, width - inset * 2)
            columns = max(1, Int((available + 18) / 174))
            cardWidth = min(196, floor((available - CGFloat(columns - 1) * 18) / CGFloat(columns)))
            left = max(0, floor((width - CGFloat(columns) * cardWidth - CGFloat(columns - 1) * 18) / 2))
        }
        override func shouldInvalidateLayout(forBoundsChange bounds: NSRect) -> Bool {
            bounds.width != width
        }
        override var collectionViewContentSize: NSSize {
            let rows = (count + columns - 1) / columns
            return NSSize(width: width, height: rows > 0 ? CGFloat(rows) * strideY + 16 : 0)
        }
        override func layoutAttributesForItem(at path: IndexPath) -> NSCollectionViewLayoutAttributes? {
            guard path.item < count else { return nil }
            let attr = NSCollectionViewLayoutAttributes(forItemWith: path)
            attr.frame = NSRect(
                x: left + CGFloat(path.item % columns) * (cardWidth + 18),
                y: 20 + CGFloat(path.item / columns) * strideY, width: cardWidth, height: height)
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

    private final class ShelfCell: NSCollectionViewItem {
        static let identifier = NSUserInterfaceItemIdentifier("GameCover")
        private var row: Item?
        private var query = ""
        override func loadView() { view = NSHostingView(rootView: AnyView(EmptyView())) }
        override var isSelected: Bool { didSet { render() } }
        func configure(_ row: Item, _ query: String) {
            self.row = row
            self.query = query
            render()
        }
        private func render() {
            guard let row, let host = view as? NSHostingView<AnyView> else { return }
            host.rootView = AnyView(
                GameCard(row: row, selected: isSelected, query: query).accessibilityElement(children: .combine))
            view.setAccessibilityLabel(row.title)
        }
    }
}
