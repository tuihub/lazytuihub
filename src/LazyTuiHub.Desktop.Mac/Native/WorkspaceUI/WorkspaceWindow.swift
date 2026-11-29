import SwiftUI

private let minimumWorkspaceWidth: CGFloat = 540

struct WorkspaceApp: App {
    @NSApplicationDelegateAdaptor(WorkspaceDelegate.self) private var delegate
    let workspace: WorkspaceSession

    init() {
        guard let session = WorkspaceSession.current else {
            preconditionFailure("The native host must install a workspace session before launching WorkspaceApp.")
        }
        workspace = session
    }

    var body: some Scene {
        Window("LazyTuiHub", id: "workspace") {
            WorkspaceView(workspace: workspace)
                .frame(minWidth: minimumWorkspaceWidth, minHeight: 340)
                .onAppear { workspace.start() }
        }
        .defaultSize(width: 980, height: 610)
        .restorationBehavior(.disabled)
        .defaultLaunchBehavior(.presented)
        .commands {
            SidebarCommands()
            WorkspaceCommands(workspace: workspace)
        }
    }
}

final class WorkspaceDelegate: NSObject, NSApplicationDelegate {
    func applicationDidFinishLaunching(_ notification: Notification) {
        DispatchQueue.main.async {
            // Command-line launches can finish without a Finder open event.
            if !NSApp.windows.contains(where: { $0.identifier?.rawValue == "workspace" }) {
                _ = NSApp.delegate?.applicationOpenUntitledFile?(NSApp)
            }
        }
    }
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { true }
}

struct WorkspaceView: View {
    let workspace: WorkspaceSession
    private let preferredPaneWidth: CGFloat = 320
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    @State private var columns = NavigationSplitViewVisibility.all
    @State private var restoreSidebar = false
    @State private var sidebarWidth: CGFloat = 0
    @State private var searchPresented = false
    @FocusState private var searchFocused: Bool
    @FocusState private var listFocused: Bool

    var body: some View {
        let contentWidth = workspace.customPage == nil ? 2 * preferredPaneWidth : minimumWorkspaceWidth
        let expandedWidth = sidebarWidth + contentWidth
        Group {
            if let custom = workspace.customPage {
                NavigationSplitView(columnVisibility: $columns) {
                    navigation
                } detail: {
                    PluginContent(view: custom).id(ObjectIdentifier(custom))
                }
            } else {
                NavigationSplitView(columnVisibility: $columns) {
                    navigation
                } content: {
                    collection.navigationSplitViewColumnWidth(min: 210, ideal: preferredPaneWidth)
                } detail: {
                    detail
                }
                .searchable(
                    text: Binding(get: { workspace.search }, set: workspace.filterText),
                    isPresented: $searchPresented, placement: .toolbar, prompt: "Search in \(workspace.title)"
                )
                .searchFocused($searchFocused)
                .background { CompactToolbarSearch(hasQuery: !workspace.search.isEmpty) }
            }
        }
        .onGeometryChange(for: Bool.self) { frame in
            frame.size.width < expandedWidth
        } action: { narrow in
            withAnimation(reduceMotion ? nil : .default) {
                if narrow && columns == .all {
                    restoreSidebar = true
                    columns = workspace.customPage == nil ? .doubleColumn : .detailOnly
                } else if !narrow && restoreSidebar {
                    columns = .all
                }
            }
        }
        .onChange(of: columns) {
            if columns == .all { restoreSidebar = false }
        }
        .onChange(of: workspace.customPage != nil) { _, customPage in
            if columns != .all { columns = customPage ? .detailOnly : .doubleColumn }
        }
        .navigationTitle(workspace.title)
        .toolbar {
            ToolbarItem {
                Button("Reload", systemImage: "arrow.clockwise") { workspace.load() }
                    .disabled(!workspace.canReload)
            }
            ForEach(workspace.commands) { command in
                ToolbarItem { WorkspaceCommandButton(command: command) }
            }
        }
        .onChange(of: workspace.findRequest) {
            searchPresented = true
            searchFocused = true
        }
        .onChange(of: workspace.focusListRequest) { listFocused = true }
        .sheet(item: Binding(get: { workspace.form }, set: { if $0 == nil { workspace.dismissForm() } })) { form in
            WorkspaceForm(form: form, workspace: workspace)
        }
    }

    private var navigation: some View {
        List(selection: Binding<String?>(get: { workspace.page }, set: { if let id = $0 { workspace.openPage(id) } })) {
            ForEach(workspace.destinations) { destination in
                Label(destination.title, systemImage: destination.symbol).tag(destination.id)
            }
        }
        .listStyle(.sidebar)
        .onGeometryChange(for: CGFloat.self) {
            $0.size.width
        } action: { width in
            if columns == .all && width > 0 { sidebarWidth = width }
        }
        .accessibilityLabel("Navigation")
    }

    private var collection: some View {
        VStack(spacing: 0) {
            if !workspace.filters.isEmpty {
                Grid(alignment: .leading) {
                    ForEach(workspace.filters) { filter in
                        GridRow {
                            Text(filter.title + ":").foregroundStyle(.secondary).gridColumnAlignment(.trailing)
                            Picker(
                                filter.title,
                                selection: Binding(
                                    get: { workspace.choices[filter.id] ?? filter.choices.first?.id ?? "" },
                                    set: { workspace.setFilter(filter.id, value: $0) })
                            ) {
                                ForEach(filter.choices) { Text($0.title).tag($0.id) }
                            }.labelsHidden()
                        }
                    }
                }.padding([.top, .horizontal])
            }
            Group {
                if workspace.multiple {
                    List(workspace.visibleRows, selection: Binding(get: { workspace.selection }, set: workspace.select))
                    { row in
                        item(row)
                    }
                } else {
                    List(
                        workspace.visibleRows,
                        selection: Binding<String?>(
                            get: { workspace.selectedItem }, set: { workspace.select(Set([$0].compactMap { $0 })) })
                    ) { row in
                        item(row)
                    }
                }
            }
            .focused($listFocused)
            .accessibilityLabel("Items")
            .overlay {
                if workspace.visibleRows.isEmpty {
                    Text(workspace.search.isEmpty ? workspace.empty : "No results for “\(workspace.search)”.")
                        .foregroundStyle(.secondary).multilineTextAlignment(.center).padding()
                }
            }
            if !workspace.cursor.isEmpty {
                Button("Load More") { workspace.load(append: true) }.padding(.bottom)
            }
        }
    }

    private func item(_ row: Item) -> some View {
        VStack(alignment: .leading) {
            Text(row.title)
            if !row.subtitle.isEmpty { Text(row.subtitle).font(.caption).foregroundStyle(.secondary) }
            if let value = row.progress { ProgressView(value: value) }
        }.tag(row.id)
    }

    private var detail: some View {
        VStack(alignment: .leading, spacing: 12) {
            if let detail = workspace.detail {
                Text(detail.title).font(.title2).accessibilityAddTraits(.isHeader)
                if let actions = detail.actions, !actions.isEmpty {
                    ViewThatFits {
                        HStack { detailButtons(actions) }
                        VStack(alignment: .leading) { detailButtons(actions) }
                    }
                }
                if let custom = workspace.customDetail {
                    PluginContent(view: custom).id(ObjectIdentifier(custom))
                } else {
                    ScrollView {
                        Text(workspace.resultText ?? detail.text).textSelection(.enabled)
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                }
            }
            Spacer(minLength: 0)
            HStack {
                if !workspace.notice.isEmpty { Text(workspace.notice).font(.callout).foregroundStyle(.secondary) }
                if workspace.busy { ProgressView().controlSize(.small).accessibilityLabel("Operation in progress") }
            }
        }
        .padding().frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }

    @ViewBuilder private func detailButtons(_ actions: [Action]) -> some View {
        ForEach(actions) { action in
            Button(action.commandTitle) {
                if let id = workspace.selectedItem { workspace.perform(action, item: id) }
            }.disabled(!workspace.canAct)
        }
    }
}

private struct PluginContent: NSViewRepresentable {
    let view: NSView
    func makeNSView(context: Context) -> NSView { view }
    func updateNSView(_ nsView: NSView, context: Context) {}
}
