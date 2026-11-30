import SwiftUI

struct WorkspaceSettings: View {
    let workspace: WorkspaceSession
    @State private var connecting = false
    @State private var endpoint = ""
    var body: some View {
        TabView(selection: Binding(get: { workspace.page ?? "account" }, set: workspace.openPage)) {
            ForEach(workspace.destinations) { tab in
                ScrollView {
                    VStack(alignment: .leading, spacing: 12) {
                        if tab.id == workspace.page {
                            pageContent
                            if workspace.busy {
                                HStack {
                                    ProgressView().controlSize(.small)
                                    Text(workspace.submitting ? "Working…" : "Loading…")
                                    if workspace.submitting { Button("Cancel") { workspace.cancel() } }
                                }
                            }
                            if !workspace.notice.isEmpty { Text(workspace.notice).textSelection(.enabled) }
                        }
                    }.frame(maxWidth: .infinity, alignment: .leading).padding(22)
                }.tabItem { Label(tab.title, systemImage: tab.icon ?? "externaldrive") }.tag(tab.id)
            }
        }.frame(minWidth: 540, idealWidth: 600, minHeight: 480, idealHeight: 520)
            .sheet(isPresented: $connecting) {
                VStack(alignment: .leading, spacing: 16) {
                    Text("Connect to a workspace").font(.headline)
                    TextField("HTTPS address", text: $endpoint)
                    HStack {
                        Spacer()
                        Button("Cancel") { connecting = false }.keyboardShortcut(.cancelAction)
                        Button("Connect") {
                            connecting = false
                            workspace.relaunch("remote", value: endpoint)
                        }.keyboardShortcut(.defaultAction)
                    }
                }.padding(20).frame(width: 420)
            }
    }
    @ViewBuilder private var pageContent: some View {
        if workspace.page == "account" {
            Text("Current workspace").font(.headline)
            LabeledContent(
                workspace.location.contains("://") ? "Remote server" : "Local database", value: workspace.location)
            HStack {
                Button("Open Local Workspace…") {
                    let panel = NSOpenPanel()
                    panel.begin { if $0 == .OK, let url = panel.url { workspace.relaunch("local", value: url.path) } }
                }
                Button("Connect to Server…") { connecting = true }
            }
            Divider()
            if !workspace.pageActions.isEmpty {
                Text("Account").font(.headline)
                ForEach(workspace.pageActions) { action in
                    Button(action.commandTitle) { workspace.perform(action, item: "") }
                }
            }
        } else if !workspace.sections.isEmpty {
            WorkspaceRecords(workspace: workspace, sections: workspace.sections, showsEmptySections: true)
            if workspace.page == "plugins" {
                Button("Restart Now") { workspace.relaunch("restart") }
            } else if workspace.page == "dao" {
                ForEach(workspace.pageActions) { action in
                    Button(action.commandTitle) { workspace.perform(action, item: "") }
                }
            } else {
                let scans = workspace.pageActions.filter { $0.fields?.contains(where: { $0.kind == "folder" }) == true }
                if !scans.isEmpty {
                    Menu("Add Scan Folder…", systemImage: "folder.badge.plus") {
                        ForEach(scans) { action in Button(action.title) { workspace.perform(action, item: "") } }
                    }.fixedSize()
                }
                let providers = workspace.pageActions.filter {
                    $0.fields?.contains(where: { $0.kind == "folder" }) != true
                }
                if !providers.isEmpty
                    && workspace.sections.contains(where: { $0.records.contains(where: { $0.connected == true }) })
                {
                    Menu("Connect Another Account…") {
                        ForEach(providers) { action in Button(action.title) { workspace.perform(action, item: "") } }
                    }.fixedSize()
                }
            }
        } else if !workspace.visibleRows.isEmpty {
            ForEach(workspace.visibleRows) { row in
                DisclosureGroup(
                    isExpanded: Binding(
                        get: { workspace.selectedItem == row.id }, set: { if $0 { workspace.select([row.id]) } })
                ) {
                    if workspace.selectedItem == row.id, let detail = workspace.detail {
                        Text(detail.text).foregroundStyle(.secondary)
                        ForEach(detail.actions ?? []) { action in
                            Button(action.commandTitle) { workspace.perform(action, item: row.id) }
                        }
                    }
                } label: {
                    Text(row.title)
                }
                Divider()
            }
        } else if !workspace.loading {
            Text(workspace.empty).foregroundStyle(.secondary)
        }
    }
}
