import SwiftUI

struct EmbeddedWorkspace: View {
    let parent: WorkspaceSession
    let key, title: String
    let showsNavigation: Bool
    @State private var child: WorkspaceSession?

    var body: some View {
        Group {
            if let child {
                WorkspacePaneBody(workspace: child, title: title, showsNavigation: showsNavigation).workspaceSheet(
                    child)
            } else {
                ProgressView()
            }
        }
        .frame(height: 340)
        .background(.background, in: RoundedRectangle(cornerRadius: 6))
        .clipShape(RoundedRectangle(cornerRadius: 6))
        .overlay { RoundedRectangle(cornerRadius: 6).strokeBorder(.separator) }
        .task {
            await Task.yield()
            guard !Task.isCancelled, child == nil, let page = parent.page else { return }
            let session = parent.makeWindow(UUID().uuidString)
            WorkspaceSession.sessions[session.surface] = session
            child = session
            session.openWindow(
                ComponentWindowRoute(parent: parent.surface, page: page, key: key, title: title, initialAction: nil))
        }
        .onDisappear {
            if let child {
                child.closeWindow()
                WorkspaceSession.sessions.removeValue(forKey: child.surface)
            }
            child = nil
        }
    }
}

private struct WorkspacePaneBody: View {
    let workspace: WorkspaceSession
    let title: String
    let showsNavigation: Bool
    @State private var sidebar = true
    @State private var pushed = false
    @State private var width: CGFloat = 0
    @FocusState private var listFocus: Bool

    private var layout: WorkspaceLayout {
        WorkspaceLayout(
            kind: workspace.surfaceKind, width: width, inspectorVisible: workspace.inspectorVisible,
            isOnboarding: false, isPushed: pushed)
    }

    var body: some View {
        VStack(spacing: 0) {
            HStack {
                if showsNavigation {
                    Button("Toggle navigation", systemImage: "sidebar.left") { sidebar.toggle() }.labelStyle(.iconOnly)
                }
                if layout.isPushedDetail {
                    Button("Back", systemImage: "chevron.backward", action: back)
                } else {
                    WorkspaceCollectionTitle(title: title, total: workspace.total, compact: layout.isCompact)
                }
                Spacer()
                if layout.kind == .games {
                    Picker(
                        "Library view",
                        selection: Binding(get: { workspace.tableView }, set: { workspace.tableView = $0 })
                    ) {
                        Label("Grid", systemImage: "square.grid.2x2").tag(false)
                        Label("Table", systemImage: "list.bullet").tag(true)
                    }.pickerStyle(.segmented).labelsHidden().fixedSize()
                }
                if layout.showsGameInspector {
                    Button("Toggle inspector", systemImage: "sidebar.right") { workspace.inspectorVisible.toggle() }
                        .labelStyle(.iconOnly)
                }
                if workspace.document == nil && workspace.presentation != "settings" {
                    TextField("Search collection", text: Binding(get: { workspace.search }, set: workspace.filterText))
                        .textFieldStyle(.roundedBorder).frame(maxWidth: 164)
                }
                ForEach(workspace.pageActions) { action in
                    Button(action.commandTitle) { workspace.perform(action, item: "") }
                }
            }.padding(8)
            Divider()
            HStack(spacing: 0) {
                if showsNavigation && sidebar {
                    WorkspaceSidebar(workspace: workspace, onboarding: false, showsFooter: false)
                        .frame(width: min(180, width * 0.32))
                    Divider()
                }
                panel
            }
            if !workspace.visibleNotice.isEmpty {
                Text(workspace.visibleNotice).font(.caption).padding(4)
            }
        }
        .onGeometryChange(for: CGFloat.self) {
            $0.size.width
        } action: {
            width = $0
        }
        .onChange(of: layout.shouldAutoCollapseSidebar, initial: true) { sidebar = !layout.shouldAutoCollapseSidebar }
        .onExitCommand { if layout.isPushedDetail { back() } }
    }

    @ViewBuilder private var panel: some View {
        if let document = workspace.document {
            DocumentView(document: document, workspace: workspace)
        } else if workspace.presentation == "settings" {
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    ForEach(workspace.sections, id: \.title) { section in
                        Text(section.title).font(.headline)
                        ForEach(section.records) { record in RecordCard(record: record, workspace: workspace) }
                    }
                }.padding()
            }
        } else if layout.isPushedDetail {
            detail
        } else if layout.showsReaderSplit || (layout.showsGameInspector && workspace.inspectorVisible) {
            HStack(spacing: 0) {
                collection.frame(width: layout.kind == .games ? max(230, width * 0.54) : layout.articleListIdealWidth)
                Divider()
                detail.frame(minWidth: 240)
            }
        } else {
            collection
        }
    }

    private var collection: some View {
        WorkspaceCollection(workspace: workspace, isFocused: listFocus) { if layout.isCompact { pushed = true } }
            .focused($listFocus)
    }
    private var detail: some View {
        WorkspaceDetail(
            workspace: workspace, readingHorizontalPadding: layout.readingHorizontalPadding,
            compactDetail: layout.isCompact)
    }
    private func back() {
        pushed = false
        listFocus = true
    }
}
