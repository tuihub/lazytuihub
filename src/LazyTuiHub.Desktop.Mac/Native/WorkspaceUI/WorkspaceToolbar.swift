import SwiftUI

struct WorkspaceCollectionTitle: View {
    let title: String
    let total: Int?
    let compact: Bool

    var body: some View {
        HStack(spacing: 6) {
            Text(title)
                .font(.headline)
                .lineLimit(1)
            if !compact, let total {
                Text(total.formatted())
                    .font(.subheadline)
                    .monospacedDigit()
                    .foregroundStyle(.secondary)
            }
        }
        .accessibilityElement(children: .combine)
    }
}

struct ReaderToolbar: ToolbarContent {
    let workspace: WorkspaceSession
    let layout: WorkspaceLayout
    let activeTitle: String
    let listColumnWidth: CGFloat
    let goBack: () -> Void
    let openURL: OpenURLAction

    var body: some ToolbarContent {
        if layout.isPushedDetail {
            ToolbarItem(placement: .navigation) {
                Button(action: goBack) {
                    Label(activeTitle, systemImage: "chevron.left")
                        .labelStyle(.titleAndIcon)
                }
                .keyboardShortcut(.cancelAction)
                .help("Back (⌘[)")
            }
            if #available(macOS 26.0, *) {
                ToolbarSpacer(.flexible, placement: .automatic)
            }
            detailActionGroup(placement: .primaryAction)
        } else if !layout.isOnboarding {
            if layout.showsReaderSplit {
                titleItem(width: max(160, listColumnWidth - 68), compact: false)
                ToolbarItem(placement: .navigation) {
                    reloadButton
                }
                detailActionGroup(placement: .navigation)
            } else {
                titleItem(width: nil, compact: true)
                ToolbarItem(placement: .navigation) {
                    reloadButton
                }
            }
            if #available(macOS 26.0, *) {
                ToolbarSpacer(.flexible, placement: .automatic)
            }
        } else if #available(macOS 26.0, *) {
            ToolbarSpacer(.flexible, placement: .automatic)
        }
    }

    @ToolbarContentBuilder
    private func titleItem(width: CGFloat?, compact: Bool) -> some ToolbarContent {
        let content = WorkspaceCollectionTitle(title: activeTitle, total: workspace.total, compact: compact)
            .frame(width: width, alignment: .leading)
        if #available(macOS 26.0, *) {
            ToolbarItem(placement: .navigation) { content }
                .sharedBackgroundVisibility(.hidden)
        } else {
            ToolbarItem(placement: .navigation) { content }
        }
    }

    private var reloadButton: some View {
        Button("Reload", systemImage: "arrow.clockwise") { workspace.load() }
            .disabled(!workspace.canReload)
            .help("Reload (⌘R)")
    }

    @ToolbarContentBuilder
    private func detailActionGroup(placement: ToolbarItemPlacement) -> some ToolbarContent {
        if let detail = workspace.detail {
            ToolbarItemGroup(placement: placement) {
                if let action = detail.actions?.first(where: { $0.role == "toggleRead" }),
                    let id = workspace.selectedItem
                {
                    Button(action.title, systemImage: "checkmark.circle") {
                        workspace.perform(action, item: id)
                    }
                    .labelStyle(.titleAndIcon)
                    .disabled(!workspace.canAct)
                    .help(action.title + " (M)")
                }
                if let url = detail.webURL {
                    Button("Open Original", systemImage: "safari") { openURL(url) }
                        .labelStyle(.titleAndIcon)
                        .help(url.absoluteString)
                }
            }
        }
    }
}

struct GamesToolbar: ToolbarContent {
    let workspace: WorkspaceSession
    let layout: WorkspaceLayout
    let activeTitle: String
    let goBack: () -> Void

    var body: some ToolbarContent {
        if layout.isPushedDetail {
            pushedDetailItems
        } else {
            shelfItems
        }
    }

    @ToolbarContentBuilder
    private var pushedDetailItems: some ToolbarContent {
        ToolbarItem(placement: .navigation) {
            Button(action: goBack) {
                Label(activeTitle, systemImage: "chevron.left")
                    .labelStyle(.titleAndIcon)
            }
            .keyboardShortcut(.cancelAction)
            .help("Back (⌘[)")
        }
        if #available(macOS 26.0, *) {
            ToolbarSpacer(.flexible, placement: .automatic)
        }
        if let id = workspace.selectedItem, let actions = workspace.detail?.actions, !actions.isEmpty {
            if let edit = actions.first(where: { $0.role == "edit" }) {
                ToolbarItem(placement: .primaryAction) {
                    Button(edit.commandTitle, systemImage: "pencil") {
                        workspace.perform(edit, item: id)
                    }
                    .labelStyle(.titleAndIcon)
                    .buttonStyle(.borderedProminent)
                    .disabled(!workspace.canAct)
                }
            }
            let secondary = actions.filter { $0.role != "edit" }
            if !secondary.isEmpty {
                ToolbarItem(placement: .primaryAction) {
                    Menu {
                        ForEach(secondary) { action in
                            Button(action.commandTitle) { workspace.perform(action, item: id) }
                        }
                    } label: {
                        Image(systemName: "ellipsis")
                    }
                    .menuIndicator(.hidden)
                    .disabled(!workspace.canAct)
                    .accessibilityLabel("More actions")
                    .help("More actions")
                }
            }
        }
    }

    @ToolbarContentBuilder
    private var shelfItems: some ToolbarContent {
        if #available(macOS 26.0, *) {
            ToolbarItem(placement: .navigation) {
                WorkspaceCollectionTitle(title: activeTitle, total: workspace.total, compact: layout.isCompact)
            }
            .sharedBackgroundVisibility(.hidden)
        } else {
            ToolbarItem(placement: .navigation) {
                WorkspaceCollectionTitle(title: activeTitle, total: workspace.total, compact: layout.isCompact)
            }
        }

        if layout.isCompact {
            ToolbarItemGroup(placement: .primaryAction) {
                compactViewMenu
                filterMenu(compact: true)
            }
        } else {
            ToolbarItem(placement: .navigation) {
                libraryPicker
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .labelStyle(.iconOnly)
            }
            ToolbarItem(placement: .navigation) {
                filterMenu(compact: false)
            }
            ForEach(workspace.commands.filter { $0.symbol != nil }) { command in
                ToolbarItem(placement: .navigation) {
                    WorkspaceCommandButton(command: command)
                }
            }
            if #available(macOS 26.0, *) {
                ToolbarSpacer(.flexible, placement: .automatic)
            }
            ToolbarItem(placement: .automatic) {
                Button("Inspector", systemImage: "sidebar.right") {
                    workspace.inspectorVisible.toggle()
                }
                .help("Show or Hide Inspector (⌥⌘I)")
            }
        }
    }

    private var compactViewMenu: some View {
        Menu {
            libraryPicker.pickerStyle(.inline)
        } label: {
            Image(systemName: workspace.tableView ? "list.bullet" : "square.grid.2x2")
        }
        .menuIndicator(.hidden)
        .accessibilityLabel("Library view")
        .help("Library view")
    }

    private var libraryPicker: some View {
        Picker("Library view", selection: Binding(get: { workspace.tableView }, set: { workspace.tableView = $0 })) {
            Label("Grid", systemImage: "square.grid.2x2").tag(false)
            Label("Table", systemImage: "list.bullet").tag(true)
        }
    }

    private func filterMenu(compact: Bool) -> some View {
        let sort = workspace.filters.first(where: { $0.id == "sort" })
        let title =
            sort?.choices.first(where: { $0.id == (workspace.choices["sort"] ?? sort?.choices.first?.id) })?.title
            ?? "Filter"
        return Menu {
            ForEach(workspace.filters.filter { $0.sidebar != true }) { filter in
                Picker(
                    filter.title,
                    selection: Binding(
                        get: { workspace.choices[filter.id] ?? filter.choices.first?.id ?? "" },
                        set: { workspace.setFilter(filter.id, value: $0) }
                    )
                ) {
                    ForEach(filter.choices) { Text($0.title).tag($0.id) }
                }
            }
        } label: {
            if compact {
                Image(systemName: "arrow.up.arrow.down")
            } else {
                HStack(spacing: 5) {
                    Image(systemName: "arrow.up.arrow.down")
                    Text(title).lineLimit(1)
                }
            }
        }
        .menuIndicator(compact ? .hidden : .automatic)
        .accessibilityLabel("Sort and filter")
        .help("Sort and filter")
    }
}

struct GenericToolbar: ToolbarContent {
    let workspace: WorkspaceSession
    let activeTitle: String
    let layout: WorkspaceLayout
    let goBack: () -> Void

    var body: some ToolbarContent {
        if layout.isPushedDetail {
            ToolbarItem(placement: .navigation) {
                Button(action: goBack) {
                    Label(activeTitle, systemImage: "chevron.left")
                        .labelStyle(.titleAndIcon)
                }
                .keyboardShortcut(.cancelAction)
                .help("Back (⌘[)")
            }
        } else if !layout.isOnboarding {
            if #available(macOS 26.0, *) {
                ToolbarItem(placement: .navigation) {
                    WorkspaceCollectionTitle(title: activeTitle, total: workspace.total, compact: layout.isCompact)
                }
                .sharedBackgroundVisibility(.hidden)
            } else {
                ToolbarItem(placement: .navigation) {
                    WorkspaceCollectionTitle(title: activeTitle, total: workspace.total, compact: layout.isCompact)
                }
            }
            if workspace.multiple {
                ForEach(workspace.commands) { command in
                    ToolbarItem { WorkspaceCommandButton(command: command) }
                }
            }
        }
        if #available(macOS 26.0, *) {
            ToolbarSpacer(.flexible, placement: .automatic)
        }
    }
}
