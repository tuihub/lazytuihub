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
            WorkspaceCommands(mainWorkspace: workspace)
        }
        WindowGroup(for: ComponentWindowRoute.self) { route in
            if let route = route.wrappedValue { ComponentWindow(route: route) }
        }
        .defaultSize(width: 1020, height: 680)
        .defaultLaunchBehavior(.suppressed)
        .restorationBehavior(.disabled)
        Settings { UtilityWorkspace(surface: "settings") }
        Window("Run Operation", id: "operations") { UtilityWorkspace(surface: "operations") }
            .defaultSize(width: 720, height: 480)
            .defaultLaunchBehavior(.suppressed)
        Window("Diagnostics", id: "diagnostics") { UtilityWorkspace(surface: "diagnostics") }
            .defaultSize(width: 780, height: 520)
            .defaultLaunchBehavior(.suppressed)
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

struct WorkspaceView: View {
    let workspace: WorkspaceSession
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @Environment(\.openURL) private var openURL
    @SceneStorage("workspace.section") private var restoredSection = ""
    @State private var restored = false
    @State private var columns = NavigationSplitViewVisibility.all
    @State private var autoCollapsedSidebar = false
    @State private var width: CGFloat = 1120
    @State private var readerListWidth: CGFloat = 310
    @State private var pushed = false
    @State private var searchPresented = false
    @FocusState private var searchFocused: Bool
    private enum Region { case sidebar, collection, detail }
    @FocusState private var region: Region?

    private var firstSubscription: Bool {
        workspace.surfaceKind == .reader && workspace.emptyAction != nil && workspace.visibleRows.isEmpty
            && workspace.detail == nil && workspace.search.isEmpty && workspace.selectedItem == nil
            && workspace.connection == "connected"
    }

    private var onboarding: Bool {
        firstSubscription && workspace.emptyAction?.id == "subscribe"
    }

    private var layout: WorkspaceLayout {
        WorkspaceLayout(
            kind: workspace.surfaceKind,
            width: width,
            inspectorVisible: workspace.inspectorVisible,
            isOnboarding: firstSubscription,
            isPushed: pushed
        )
    }

    private var showsSearch: Bool { searchPresented || searchFocused || !workspace.search.isEmpty }

    private var activeTitle: String {
        guard let selected = workspace.selectedSidebarRow,
            let group = workspace.destinations.first(where: { $0.id == selected.page })?.groups?.first
        else { return workspace.title }
        return group.choices.first(where: { $0.id == selected.value })?.title ?? workspace.title
    }

    private var backAction: (() -> Void)? {
        layout.isPushedDetail ? { goBack() } : nil
    }

    var body: some View {
        navigation
            .onChange(of: layout.shouldAutoCollapseSidebar, initial: true) {
                syncSidebarCollapse()
            }
            .onChange(of: columns) {
                if columns == .all { autoCollapsedSidebar = false }
            }
            .onChange(of: workspace.destinations.map(\.id), initial: true) {
                restoreLastSectionIfNeeded()
            }
            .onChange(of: workspace.selectedSidebarRow) {
                pushed = false
                if restored, let page = workspace.page,
                    workspace.destinations.first(where: { $0.id == page })?.groups?.isEmpty == false
                {
                    restoredSection = page
                }
            }
            .onChange(of: workspace.documentNavigation) {
                searchFocused = false
                searchPresented = false
            }
            .onChange(of: searchFocused) {
                if !searchFocused && workspace.search.isEmpty { searchPresented = false }
            }
            .onChange(of: workspace.findRequest) {
                searchPresented = true
                searchFocused = true
            }
            .onChange(of: workspace.focusListRequest) {
                if workspace.surfaceKind != .games { region = .collection }
            }
            .onExitCommand(perform: handleEscape)
            .onKeyPress(keys: [.tab], phases: .down, action: cycleFocusRegion)
            .onKeyPress(keys: ["m"], phases: .down, action: toggleRead)
            .focusedSceneValue(\.activeWorkspace, workspace)
            .workspaceSheet(workspace)
    }

    private var navigation: some View {
        NavigationSplitView(columnVisibility: $columns) {
            WorkspaceSidebar(workspace: workspace, onboarding: onboarding)
                .focused($region, equals: .sidebar)
                .navigationSplitViewColumnWidth(min: 200, ideal: 210, max: 260)
        } detail: {
            detailSurface
                .toolbar { activeToolbar }
                .navigationTitle(activeTitle)
        }
        .focusedSceneValue(\.workspaceBack, backAction)
        .searchable(
            text: Binding(get: { workspace.search }, set: workspace.filterText),
            isPresented: $searchPresented,
            placement: .toolbar,
            prompt: "Search in " + workspace.title
        )
        .defaultFocus($region, .sidebar)
        .searchFocused($searchFocused)
        .background {
            CompactToolbarSearch(
                expanded: showsSearch,
                expandedWidth: layout.expandedSearchWidth
            ).animation(reduceMotion ? nil : .easeInOut, value: showsSearch)
        }
        .background { WindowMetrics { width = $0 } }
    }

    private var detailSurface: some View {
        VStack(spacing: 0) {
            if workspace.connection != "connected" {
                ConnectionBanner(workspace: workspace)
            }
            contentBody
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .overlay(alignment: .bottomTrailing) {
            WorkspaceStatusToast(
                notice: workspace.connection == "connected" ? workspace.visibleNotice : "",
                onRetry: workspace.retryAppend.map { append in { workspace.load(append: append) } },
                onDismiss: { workspace.dismissNotice() }
            )
            .animation(reduceMotion ? nil : .easeOut(duration: 0.2), value: workspace.visibleNotice)
        }
    }

    @ViewBuilder
    private var contentBody: some View {
        if let custom = workspace.customPage {
            PluginContent(view: custom).id(ObjectIdentifier(custom))
        } else if let document = workspace.document {
            DocumentView(document: document, workspace: workspace)
        } else if firstSubscription {
            WorkspaceEmpty(workspace: workspace)
                .frame(maxWidth: .infinity, maxHeight: .infinity)
        } else if layout.isCompact {
            if pushed {
                WorkspaceDetail(
                    workspace: workspace,
                    readingHorizontalPadding: layout.readingHorizontalPadding,
                    compactDetail: true
                )
                .focused($region, equals: .detail)
                .background { PushedDetailResponder(back: goBack) }
            } else {
                collectionView
            }
        } else if layout.kind == .games && workspace.visibleRows.isEmpty && workspace.selectedItem == nil {
            collectionView
        } else if layout.showsGameInspector {
            collectionView.inspector(
                isPresented: Binding(get: { workspace.inspectorVisible }, set: { workspace.inspectorVisible = $0 })
            ) {
                WorkspaceDetail(
                    workspace: workspace,
                    readingHorizontalPadding: layout.readingHorizontalPadding,
                    compactDetail: false
                )
                .focused($region, equals: .detail)
                .inspectorColumnWidth(min: 320, ideal: 358, max: 420)
            }
        } else {
            HSplitView {
                collectionView
                    .frame(
                        minWidth: 280,
                        idealWidth: layout.articleListIdealWidth,
                        maxWidth: layout.articleListMaxWidth
                    )
                    .onGeometryChange(for: CGFloat.self) {
                        $0.size.width
                    } action: { newWidth in
                        if newWidth >= 240 { readerListWidth = newWidth }
                    }
                WorkspaceDetail(
                    workspace: workspace,
                    readingHorizontalPadding: layout.readingHorizontalPadding,
                    compactDetail: false
                )
                .focused($region, equals: .detail)
                .frame(minWidth: 210, maxWidth: .infinity)
            }
        }
    }

    @ToolbarContentBuilder
    private var activeToolbar: some ToolbarContent {
        switch layout.kind {
        case .reader:
            ReaderToolbar(
                workspace: workspace,
                layout: layout,
                activeTitle: activeTitle,
                listColumnWidth: readerListWidth,
                goBack: goBack,
                openURL: openURL
            )
        case .games:
            GamesToolbar(workspace: workspace, layout: layout, activeTitle: activeTitle, goBack: goBack)
        case .generic:
            GenericToolbar(workspace: workspace, activeTitle: activeTitle, layout: layout, goBack: goBack)
        }
    }

    private var collectionView: some View {
        WorkspaceCollection(
            workspace: workspace,
            isFocused: region == .collection,
            activate: { if layout.isCompact { pushed = true } }
        )
        .focused($region, equals: .collection)
    }

    private func syncSidebarCollapse() {
        withAnimation(reduceMotion ? nil : .default) {
            if layout.shouldAutoCollapseSidebar && columns == .all {
                autoCollapsedSidebar = true
                columns = .detailOnly
            } else if !layout.shouldAutoCollapseSidebar && autoCollapsedSidebar {
                columns = .all
                autoCollapsedSidebar = false
            }
        }
    }

    private func restoreLastSectionIfNeeded() {
        guard !restored, workspace.destinations.contains(where: { $0.groups?.isEmpty == false }) else { return }
        restored = true
        if !restoredSection.isEmpty,
            workspace.destinations.contains(where: { $0.id == restoredSection && $0.groups?.isEmpty == false })
        {
            workspace.openPage(restoredSection)
        }
    }

    private func handleEscape() {
        if !workspace.search.isEmpty || searchFocused {
            workspace.filterText("")
            searchPresented = false
            region = .collection
        } else {
            goBack()
        }
    }

    private func cycleFocusRegion(_ press: KeyPress) -> KeyPress.Result {
        guard press.modifiers == [.control], workspace.form == nil else { return .ignored }
        switch region {
        case .sidebar: region = .collection
        case .collection: region = layout.isCompact && !pushed ? .sidebar : .detail
        default: region = columns == .all ? .sidebar : .collection
        }
        return .handled
    }

    private func toggleRead(_ press: KeyPress) -> KeyPress.Result {
        guard press.modifiers.isEmpty, workspace.canAct, !(NSApp.keyWindow?.firstResponder is NSTextView),
            let id = workspace.selectedItem,
            let action = workspace.detail?.actions?.first(where: { $0.role == "toggleRead" })
        else { return .ignored }
        workspace.perform(action, item: id)
        return .handled
    }

    private func goBack() {
        if pushed {
            pushed = false
            if workspace.surfaceKind != .games { region = .collection }
        }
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
