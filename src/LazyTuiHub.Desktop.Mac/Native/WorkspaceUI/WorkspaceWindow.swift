import SwiftUI

struct WorkspaceApp: App {
    @NSApplicationDelegateAdaptor(WorkspaceDelegate.self) private var delegate
    let workspace: WorkspaceSession

    init() {
        guard let session = WorkspaceSession.current else {
            preconditionFailure("The native host must install the workspace session.")
        }
        workspace = session
    }

    var body: some Scene {
        Window("LazyTuiHub", id: "workspace") {
            WorkspaceView(workspace: workspace)
                .frame(minWidth: 560, minHeight: 420)
                .onAppear { workspace.start() }
                .onDisappear { workspace.suspend() }
        }
        .defaultSize(width: 1120, height: 700)
        .windowToolbarStyle(.unified(showsTitle: false))
        .restorationBehavior(.automatic)
        .defaultLaunchBehavior(.presented)
        .commands {
            SidebarCommands()
            WorkspaceCommands(workspace: workspace)
        }
        Settings { UtilityWorkspace(surface: "settings") }
        Window("Run Operation", id: "operations") { UtilityWorkspace(surface: "operations") }
            .defaultSize(width: 720, height: 480).defaultLaunchBehavior(.suppressed)
        Window("Diagnostics", id: "diagnostics") { UtilityWorkspace(surface: "diagnostics") }
            .defaultSize(width: 780, height: 520).defaultLaunchBehavior(.suppressed)
    }
}

@MainActor final class WorkspaceDelegate: NSObject, NSApplicationDelegate {
    static var shutdown: Shutdown?
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        guard let shutdown = Self.shutdown else { return .terminateNow }
        shutdown()
        return .terminateLater
    }
    func applicationDidFinishLaunching(_ notification: Notification) {
        DispatchQueue.main.async {
            if !NSApp.windows.contains(where: { $0.identifier?.rawValue == "workspace" }) {
                _ = NSApp.delegate?.applicationOpenUntitledFile?(NSApp)
            }
        }
    }
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if let window = sender.windows.first(where: { $0.identifier?.rawValue == "workspace" }) {
            window.makeKeyAndOrderFront(nil)
            return false
        }
        return true
    }
}

private struct SidebarRow: Hashable { let page, filter, value: String }

struct WorkspaceView: View {
    let workspace: WorkspaceSession
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.openSettings) private var openSettings
    @Environment(\.openURL) private var openURL
    @SceneStorage("workspace.section") private var restoredSection = ""
    @State private var restored = false
    @State private var columns = NavigationSplitViewVisibility.all
    @State private var autoCollapsed = false
    @State private var width: CGFloat = 1120
    @State private var pushed = false
    @State private var searchPresented = false
    @FocusState private var searchFocused: Bool
    private enum Region { case sidebar, collection, detail }
    @FocusState private var region: Region?
    private var shelf: Bool { workspace.presentation == "shelf" }
    private var narrow: Bool { width < (shelf ? 760 : 720) }
    private var collapseSidebar: Bool { width < (shelf ? (workspace.inspectorVisible ? 960 : 760) : 980) }
    private var selected: SidebarRow? {
        guard let page = workspace.page else { return nil }
        guard let group = workspace.destinations.first(where: { $0.id == page })?.groups?.first else {
            return SidebarRow(page: page, filter: "", value: "")
        }
        return SidebarRow(
            page: page, filter: group.id, value: workspace.choices[group.id] ?? group.choices.first?.id ?? "")
    }

    var body: some View {
        navigationWindow.focusedSceneValue(\.workspaceBack, backAction)
    }
    private var backAction: (() -> Void)? { narrow && pushed ? { goBack() } : nil }
    private var navigationWindow: some View {
        NavigationSplitView(columnVisibility: $columns) {
            Group {
                if narrow && columns == .detailOnly { navigation.toolbar(removing: .sidebarToggle) } else { navigation }
            }.focused($region, equals: .sidebar).navigationSplitViewColumnWidth(min: 200, ideal: 210, max: 260)
        } detail: {
            contents
                .toolbar { toolbar }
                .navigationTitle(activeTitle)
        }
        .searchable(
            text: Binding(get: { workspace.search }, set: workspace.filterText), isPresented: $searchPresented,
            placement: .toolbar, prompt: "Search in " + workspace.title
        )
        .defaultFocus($region, .sidebar)
        .searchFocused($searchFocused)
        .background {
            CompactToolbarSearch(expanded: searchFocused || !workspace.search.isEmpty, windowWidth: width)
                .animation(reduceMotion ? nil : .easeInOut, value: searchFocused || !workspace.search.isEmpty)
        }
        .background { WindowMetrics { width = $0 } }
        .onChange(of: collapseSidebar, initial: true) {
            withAnimation(reduceMotion ? nil : .default) {
                if collapseSidebar && columns == .all {
                    autoCollapsed = true
                    columns = .detailOnly
                } else if !collapseSidebar && autoCollapsed {
                    columns = .all
                    autoCollapsed = false
                }
            }
        }
        .onChange(of: columns) { if columns == .all { autoCollapsed = false } }
        .onChange(of: workspace.destinations.map(\.id), initial: true) {
            guard !restored, workspace.destinations.contains(where: { $0.groups?.isEmpty == false }) else { return }
            restored = true
            if !restoredSection.isEmpty,
                workspace.destinations.contains(where: { $0.id == restoredSection && $0.groups?.isEmpty == false })
            {
                workspace.openPage(restoredSection)
            }
        }
        .onChange(of: selected) {
            pushed = false
            if restored, let page = workspace.page,
                workspace.destinations.first(where: { $0.id == page })?.groups?.isEmpty == false
            {
                restoredSection = page
            }
        }
        .onChange(of: workspace.findRequest) {
            searchPresented = true
            searchFocused = true
        }
        .onChange(of: workspace.focusListRequest) { if !shelf { region = .collection } }
        .onExitCommand {
            if !workspace.search.isEmpty || searchFocused {
                workspace.filterText("")
                searchPresented = false
                region = .collection
            } else {
                goBack()
            }
        }
        .onKeyPress(keys: [.tab], phases: .down) { press in
            guard press.modifiers == [.control], workspace.form == nil else { return .ignored }
            switch region {
            case .sidebar: region = .collection
            case .collection: region = narrow && !pushed ? .sidebar : .detail
            default: region = columns == .all ? .sidebar : .collection
            }
            return .handled
        }
        .onKeyPress(keys: ["m"], phases: .down, action: toggleRead)
        .workspaceSheet(workspace)
    }

    private func toggleRead(_ press: KeyPress) -> KeyPress.Result {
        guard press.modifiers.isEmpty, workspace.canAct, !(NSApp.keyWindow?.firstResponder is NSTextView),
            let id = workspace.selectedItem,
            let action = workspace.detail?.actions?.first(where: { $0.role == "toggleRead" })
        else { return .ignored }
        workspace.perform(action, item: id)
        return .handled
    }

    private var activeTitle: String {
        guard let selected, let group = workspace.destinations.first(where: { $0.id == selected.page })?.groups?.first
        else { return workspace.title }
        return group.choices.first(where: { $0.id == selected.value })?.title ?? workspace.title
    }

    private var navigation: some View {
        List(
            selection: Binding(
                get: { selected },
                set: { value in
                    guard let value else { return }
                    if value.filter.isEmpty {
                        workspace.openPage(value.page)
                    } else {
                        workspace.open(value.page, filter: value.filter, value: value.value)
                    }
                })
        ) {
            ForEach(workspace.destinations.filter { $0.id != "operations" || $0.title == "Sign In" }) { page in
                if let group = page.groups?.first {
                    Section(page.title) {
                        ForEach(
                            onboarding
                                ? Array(group.choices.prefix(1))
                                : group.choices.filter { group.titleForSources == nil || $0.copyValue == nil }
                        ) { child in
                            sidebarChoice(child, page, group)
                        }
                    }
                    if onboarding, let add = group.addSource {
                        Button(add.title, systemImage: "plus") {
                            workspace.openAction(page.id, filter: group.id, value: "", action: add.id)
                        }.buttonStyle(.plain)
                    } else if let title = group.titleForSources {
                        Section {
                            ForEach(group.choices.filter { $0.copyValue != nil }) { child in
                                sidebarChoice(child, page, group)
                            }
                            if group.choices.allSatisfy({ $0.copyValue == nil }), let add = group.addSource {
                                Button(add.title, systemImage: "plus") {
                                    workspace.openAction(page.id, filter: group.id, value: "", action: add.id)
                                }
                                .buttonStyle(.plain).foregroundStyle(.secondary)
                            }
                        } header: {
                            HStack {
                                Text(title)
                                Spacer()
                                if let add = group.addSource, group.choices.contains(where: { $0.copyValue != nil }) {
                                    Button(add.title, systemImage: "plus") {
                                        workspace.openAction(page.id, filter: group.id, value: "", action: add.id)
                                    }
                                    .labelStyle(.iconOnly).buttonStyle(.borderless).help(add.title)
                                }
                            }
                        }
                    }
                } else {
                    Label(page.title, systemImage: page.symbol).tag(SidebarRow(page: page.id, filter: "", value: ""))
                }
            }
        }.listStyle(.sidebar).accessibilityLabel("Navigation")
            .safeAreaInset(edge: .bottom, spacing: 0) {
                HStack {
                    Circle().fill(workspace.connection == "connected" ? Color.green : Color.orange).frame(
                        width: 7, height: 7
                    ).accessibilityLabel(workspace.connection)
                    if WorkspaceSession.sessions["settings"]?.submitting == true {
                        ProgressView().controlSize(.small).accessibilityLabel("Source operation in progress")
                    }
                    Text(workspace.location.contains("://") ? workspace.location : "Local · " + workspace.location)
                        .font(.caption).lineLimit(1)
                    Spacer()
                    Button("Settings", systemImage: "gearshape", action: openSettings.callAsFunction).labelStyle(
                        .iconOnly
                    ).buttonStyle(.borderless)
                }.padding(.horizontal, 12).frame(height: 36)
            }
    }
    private func sidebarChoice(_ child: Choice, _ page: Choice, _ group: Filter) -> some View {
        Label(child.title, systemImage: child.icon ?? page.symbol)
            .badge(child.count ?? 0).tag(SidebarRow(page: page.id, filter: group.id, value: child.id))
            .contextMenu {
                ForEach(child.commands ?? []) { action in
                    Button(action.title) {
                        workspace.openAction(page.id, filter: group.id, value: child.id, action: action.id)
                    }
                }
                if let address = child.copyValue {
                    Button("Copy Address") {
                        NSPasteboard.general.clearContents()
                        NSPasteboard.general.setString(address, forType: .string)
                    }
                }
            }
    }
    private var onboarding: Bool { firstSubscription && workspace.emptyAction?.id == "subscribe" }
    private var firstSubscription: Bool {
        workspace.presentation == "stream" && workspace.emptyAction != nil && workspace.visibleRows.isEmpty
            && workspace.detail == nil && workspace.search.isEmpty && workspace.selectedItem == nil
            && workspace.connection == "connected"
    }

    @ViewBuilder private var contents: some View {
        VStack(spacing: 0) {
            if let custom = workspace.customPage {
                PluginContent(view: custom).id(ObjectIdentifier(custom))
            } else if firstSubscription {
                WorkspaceEmpty(workspace: workspace).frame(maxWidth: .infinity, maxHeight: .infinity)
            } else if narrow {
                if pushed {
                    WorkspaceDetail(workspace: workspace).focused($region, equals: .detail)
                        .background { PushedDetailResponder(back: goBack) }
                } else {
                    collection
                }
            } else if shelf && workspace.visibleRows.isEmpty && workspace.selectedItem == nil {
                collection
            } else if shelf {
                collection.inspector(
                    isPresented: Binding(get: { workspace.inspectorVisible }, set: { workspace.inspectorVisible = $0 })
                ) {
                    WorkspaceDetail(workspace: workspace).focused($region, equals: .detail).inspectorColumnWidth(
                        min: 320, ideal: 358, max: 420)
                }
            } else {
                HSplitView {
                    collection.frame(
                        minWidth: 280, idealWidth: width < 980 ? 290 : 310, maxWidth: width < 980 ? 300 : 380)
                    WorkspaceDetail(workspace: workspace).focused($region, equals: .detail).frame(
                        minWidth: 210, maxWidth: .infinity)
                }
            }
            if workspace.connection != "connected" || !workspace.notice.isEmpty {
                HStack {
                    if workspace.connection == "signin" {
                        connectionMessage(
                            "Sign in to reconnect", subtitle: workspace.location,
                            symbol: "person.crop.circle.badge.exclamationmark")
                        Spacer()
                        Button("Sign In…") {
                            WorkspaceSession.requestAccount("login")
                            openSettings()
                        }
                    } else if workspace.connection == "offline" {
                        connectionMessage("Workspace offline", subtitle: workspace.location, symbol: "wifi.slash")
                        Spacer()
                        Button("Retry") { workspace.load() }
                    } else {
                        Text(workspace.notice).font(.callout).textSelection(.enabled)
                        Spacer()
                        if let append = workspace.retryAppend { Button("Retry") { workspace.load(append: append) } }
                    }
                }.padding(8).background(.bar)
            }
        }
    }
    private func connectionMessage(_ title: String, subtitle: String, symbol: String) -> some View {
        HStack(spacing: 8) {
            Image(systemName: symbol).foregroundStyle(.orange)
            VStack(alignment: .leading, spacing: 2) {
                Text(title).font(.callout.weight(.semibold))
                Text(subtitle).font(.caption).foregroundStyle(.secondary).lineLimit(1).truncationMode(.middle)
            }
        }.accessibilityElement(children: .combine)
    }
    private var collection: some View {
        WorkspaceCollection(workspace: workspace, activate: { if narrow { pushed = true } })
            .focused($region, equals: .collection)
    }
    private func goBack() {
        if pushed {
            pushed = false
            if !shelf { region = .collection }
        }
    }
    @ToolbarContentBuilder private var toolbar: some ToolbarContent {
        if narrow && columns == .detailOnly {
            ToolbarItem(placement: .navigation) {
                Button("Show Sidebar", systemImage: "sidebar.leading") {
                    withAnimation(reduceMotion ? nil : .default) { columns = .all }
                }
            }
        }
        if narrow && pushed {
            ToolbarItem(placement: .navigation) {
                Button(activeTitle, systemImage: "chevron.left", action: goBack).keyboardShortcut(.cancelAction).help(
                    "Back")
            }
        } else if #available(macOS 26.0, *) {
            ToolbarItem(placement: .navigation) { collectionTitle }.sharedBackgroundVisibility(.hidden)
        } else {
            ToolbarItem(placement: .navigation) { collectionTitle }
        }
        if !firstSubscription && !(narrow && pushed) {
            if shelf {
                ToolbarItem(placement: narrow ? .automatic : .navigation) {
                    if narrow {
                        Menu {
                            libraryPicker.pickerStyle(.inline)
                        } label: {
                            Image(systemName: workspace.tableView ? "list.bullet" : "square.grid.2x2")
                        }.menuIndicator(.hidden).accessibilityLabel("Library view").help("Library view")
                    } else {
                        libraryPicker.pickerStyle(.segmented).labelsHidden().labelStyle(.iconOnly)
                    }
                }
                ToolbarItem(placement: narrow ? .automatic : .navigation) { filterMenu }
            } else if workspace.presentation == "stream" {
                ToolbarItem(placement: .navigation) {
                    Button("Reload", systemImage: "arrow.clockwise") { workspace.load() }.disabled(!workspace.canReload)
                }
            }
            ForEach(workspace.commands.filter { (shelf && !narrow && $0.symbol != nil) || workspace.multiple }) {
                command in
                ToolbarItem { WorkspaceCommandButton(command: command) }
            }
        }
        if workspace.presentation == "stream", !narrow || pushed, let detail = workspace.detail {
            ToolbarItemGroup(placement: .principal) {
                if let action = detail.actions?.first(where: { $0.role == "toggleRead" }),
                    let id = workspace.selectedItem
                {
                    Button(action.title, systemImage: "checkmark.circle") { workspace.perform(action, item: id) }
                        .labelStyle(.titleAndIcon).disabled(!workspace.canAct)
                }
                if let url = detail.webURL {
                    Button("Open Original", systemImage: "safari") { openURL(url) }.labelStyle(.titleAndIcon)
                        .help(url.absoluteString)
                }
            }
        }
        if shelf && narrow && pushed, let action = workspace.detail?.actions?.first(where: { $0.role == "edit" }),
            let id = workspace.selectedItem
        {
            ToolbarItem { Button(action.commandTitle, systemImage: "pencil") { workspace.perform(action, item: id) } }
        }
        if #available(macOS 26.0, *), !narrow { ToolbarSpacer(.flexible, placement: .automatic) }
        if shelf && !narrow {
            ToolbarItem { Button("Inspector", systemImage: "sidebar.right") { workspace.inspectorVisible.toggle() } }
        }
    }
    private var libraryPicker: some View {
        Picker("Library view", selection: Binding(get: { workspace.tableView }, set: { workspace.tableView = $0 })) {
            Label("Grid", systemImage: "square.grid.2x2").tag(false)
            Label("Table", systemImage: "list.bullet").tag(true)
        }
    }
    private var collectionTitle: some View {
        HStack(spacing: 6) {
            Text(activeTitle).font(.headline).lineLimit(1)
            if !narrow, let total = workspace.total {
                Text(total.formatted()).monospacedDigit().foregroundStyle(.secondary)
            }
        }.accessibilityElement(children: .combine)
    }
    private var filterMenu: some View {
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
                        set: { workspace.setFilter(filter.id, value: $0) })
                ) {
                    ForEach(filter.choices) { Text($0.title).tag($0.id) }
                }
            }
        } label: {
            if narrow {
                Image(systemName: "arrow.up.arrow.down")
            } else {
                HStack(spacing: 5) {
                    Image(systemName: "arrow.up.arrow.down")
                    Text(title).lineLimit(1)
                }
            }
        }
        .accessibilityLabel("Sort and filter").help("Sort and filter")
    }
}

struct PluginContent: NSViewRepresentable {
    let view: NSView
    func makeNSView(context: Context) -> NSView { view }
    func updateNSView(_ nsView: NSView, context: Context) {}
}

private struct PushedDetailResponder: NSViewRepresentable {
    let back: () -> Void
    func makeNSView(context: Context) -> Responder { Responder() }
    func updateNSView(_ view: Responder, context: Context) { view.back = back }

    final class Responder: NSView {
        var back: (() -> Void)?
        override var acceptsFirstResponder: Bool { true }
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            DispatchQueue.main.async { [weak self] in
                guard let self, let window, window.firstResponder === window else { return }
                window.makeFirstResponder(self)
            }
        }
        override func cancelOperation(_ sender: Any?) { back?() }
        override func keyDown(with event: NSEvent) {
            if event.charactersIgnoringModifiers == "\u{1b}" { back?() } else { super.keyDown(with: event) }
        }
    }
}
