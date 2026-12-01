import SwiftUI

struct WorkspaceSettings: View {
    let workspace: WorkspaceSession
    @State private var connecting = false
    @State private var endpoint = ""

    var body: some View {
        TabView(selection: Binding(get: { workspace.page ?? "account" }, set: workspace.openPage)) {
            ForEach(workspace.destinations) { tab in
                ScrollView {
                    VStack(alignment: .leading, spacing: 18) {
                        if tab.id == workspace.page {
                            pageContent
                            busyRow
                            if !workspace.notice.isEmpty {
                                Text(workspace.notice)
                                    .font(.callout)
                                    .foregroundStyle(.secondary)
                                    .textSelection(.enabled)
                                    .padding(.horizontal, 12)
                                    .padding(.vertical, 9)
                                    .frame(maxWidth: .infinity, alignment: .leading)
                                    .background(
                                        .quaternary.opacity(0.35),
                                        in: RoundedRectangle(cornerRadius: 8, style: .continuous)
                                    )
                            }
                        }
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(.horizontal, 24)
                    .padding(.vertical, 20)
                }
                .scrollContentBackground(.hidden)
                .tabItem { Label(tab.title, systemImage: tab.icon ?? "externaldrive") }
                .tag(tab.id)
            }
        }
        .toolbarBackgroundVisibility(.visible, for: .windowToolbar)
        .frame(minWidth: 560, idealWidth: 620, minHeight: 480, idealHeight: 540)
        .sheet(isPresented: $connecting) {
            connectServerSheet
        }
    }

    @ViewBuilder
    private var busyRow: some View {
        if workspace.busy {
            HStack(spacing: 10) {
                ProgressView().controlSize(.small)
                Text(workspace.submitting ? "Working…" : "Loading…")
                    .font(.callout)
                    .foregroundStyle(.secondary)
                Spacer()
                if workspace.submitting {
                    Button("Cancel") { workspace.cancel() }
                        .controlSize(.small)
                }
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 9)
            .background(.quaternary.opacity(0.35), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
        }
    }

    private var connectServerSheet: some View {
        VStack(alignment: .leading, spacing: 0) {
            VStack(alignment: .leading, spacing: 4) {
                Text("Connect to Remote Workspace")
                    .font(.system(size: 16, weight: .bold))
                Text("Enter the HTTPS address of a LazyTuiHub server.")
                    .font(.system(size: 12.5))
                    .foregroundStyle(.secondary)
            }
            .padding(.horizontal, 22)
            .padding(.vertical, 16)
            Divider()
            TextField("https://hub.example.com", text: $endpoint)
                .textFieldStyle(.roundedBorder)
                .padding(.horizontal, 22)
                .padding(.vertical, 18)
            Divider()
            HStack {
                Spacer()
                Button("Cancel") { connecting = false }.keyboardShortcut(.cancelAction)
                Button("Connect") {
                    connecting = false
                    workspace.relaunch("remote", value: endpoint)
                }
                .buttonStyle(.borderedProminent)
                .keyboardShortcut(.defaultAction)
                .disabled(endpoint.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
            }
            .padding(.horizontal, 22)
            .padding(.vertical, 14)
        }
        .frame(width: 420)
    }

    @ViewBuilder
    private var pageContent: some View {
        if workspace.page == "account" {
            accountTab
        } else if !workspace.sections.isEmpty {
            RecordSectionList(
                workspace: workspace,
                sections: workspace.sections,
                showsEmptySections: true,
                prominentDisconnectedActions: true,
                cardControlSize: .regular
            )
            sectionFooterActions
        } else if !workspace.visibleRows.isEmpty {
            VStack(alignment: .leading, spacing: 10) {
                ForEach(workspace.visibleRows) { row in
                    DisclosureGroup(
                        isExpanded: Binding(
                            get: { workspace.selectedItem == row.id },
                            set: { if $0 { workspace.select([row.id]) } }
                        )
                    ) {
                        if workspace.selectedItem == row.id, let detail = workspace.detail {
                            VStack(alignment: .leading, spacing: 8) {
                                Text(detail.text)
                                    .font(.callout)
                                    .foregroundStyle(.secondary)
                                HStack {
                                    ForEach(detail.actions ?? []) { action in
                                        Button(action.commandTitle) { workspace.perform(action, item: row.id) }
                                    }
                                }
                            }
                            .padding(.top, 6)
                        }
                    } label: {
                        Text(row.title)
                            .font(.system(size: 13, weight: .semibold))
                    }
                    .padding(.horizontal, 12)
                    .padding(.vertical, 10)
                    .background(.quaternary.opacity(0.4), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
                }
            }
        } else if !workspace.loading {
            Text(workspace.empty)
                .font(.callout)
                .foregroundStyle(.secondary)
        }
    }

    private var accountTab: some View {
        VStack(alignment: .leading, spacing: 18) {
            VStack(alignment: .leading, spacing: 8) {
                Text("Current workspace")
                    .font(.system(size: 12.5, weight: .semibold))
                    .foregroundStyle(.secondary)
                    .accessibilityAddTraits(.isHeader)
                VStack(alignment: .leading, spacing: 12) {
                    HStack(spacing: 10) {
                        Circle()
                            .fill(workspace.connection == "connected" ? Color.green : Color.orange)
                            .frame(width: 8, height: 8)
                        VStack(alignment: .leading, spacing: 2) {
                            Text(workspace.location.contains("://") ? "Remote server" : "Local database")
                                .font(.system(size: 13, weight: .semibold))
                            Text(workspace.location)
                                .font(.system(size: 12))
                                .foregroundStyle(.secondary)
                                .lineLimit(1)
                                .truncationMode(.middle)
                                .textSelection(.enabled)
                        }
                        Spacer()
                    }
                    HStack(spacing: 8) {
                        Button("Open Local Workspace…") {
                            let panel = NSOpenPanel()
                            panel.begin {
                                if $0 == .OK, let url = panel.url { workspace.relaunch("local", value: url.path) }
                            }
                        }
                        Button("Connect to Server…") { connecting = true }
                    }
                }
                .padding(14)
                .background(.quaternary.opacity(0.42), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
                .overlay {
                    RoundedRectangle(cornerRadius: 9, style: .continuous)
                        .strokeBorder(.primary.opacity(0.07), lineWidth: 0.5)
                }
            }

            if !workspace.pageActions.isEmpty {
                VStack(alignment: .leading, spacing: 8) {
                    Text("Account")
                        .font(.system(size: 12.5, weight: .semibold))
                        .foregroundStyle(.secondary)
                        .accessibilityAddTraits(.isHeader)
                    HStack(spacing: 10) {
                        Image(systemName: "person.crop.circle")
                            .font(.title3)
                            .foregroundStyle(.secondary)
                        Text(
                            workspace.connection == "signin"
                                ? "Sign in to access this workspace."
                                : "Manage the active workspace session."
                        )
                        .font(.callout)
                        .foregroundStyle(.secondary)
                        Spacer()
                        ForEach(workspace.pageActions) { action in
                            Button(action.commandTitle) { workspace.perform(action, item: "") }
                                .buttonStyle(.borderedProminent)
                        }
                    }
                    .padding(14)
                    .background(.quaternary.opacity(0.42), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
                    .overlay {
                        RoundedRectangle(cornerRadius: 9, style: .continuous)
                            .strokeBorder(.primary.opacity(0.07), lineWidth: 0.5)
                    }
                }
            }
        }
    }

    @ViewBuilder
    private var sectionFooterActions: some View {
        if workspace.page == "plugins" {
            HStack(spacing: 12) {
                Image(systemName: "arrow.triangle.2.circlepath")
                    .foregroundStyle(.tint)
                Text("Plugin enablement changes take effect on next launch.")
                    .font(.callout)
                    .foregroundStyle(.secondary)
                Spacer()
                Button("Restart Now") { workspace.relaunch("restart") }
                    .buttonStyle(.borderedProminent)
            }
            .padding(.horizontal, 14)
            .padding(.vertical, 11)
            .background(.tint.opacity(0.09), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
            .overlay {
                RoundedRectangle(cornerRadius: 9, style: .continuous)
                    .strokeBorder(.tint.opacity(0.22), lineWidth: 0.75)
            }
        } else if workspace.page == "dao" {
            HStack(spacing: 10) {
                ForEach(workspace.pageActions) { action in
                    Button(action.commandTitle) { workspace.perform(action, item: "") }
                        .buttonStyle(.bordered)
                }
            }
        } else {
            let scans = workspace.pageActions.filter { $0.fields?.contains(where: { $0.kind == "folder" }) == true }
            let providers = workspace.pageActions.filter {
                $0.fields?.contains(where: { $0.kind == "folder" }) != true
            }
            HStack(spacing: 10) {
                if !scans.isEmpty {
                    Menu {
                        ForEach(scans) { action in Button(action.title) { workspace.perform(action, item: "") } }
                    } label: {
                        HStack(spacing: 6) {
                            Image(systemName: "plus")
                                .font(.caption.weight(.semibold))
                            Text("Add Scan Folder…")
                        }
                    }
                    .fixedSize()
                }
                if !providers.isEmpty
                    && workspace.sections.contains(where: { $0.records.contains(where: { $0.connected == true }) })
                {
                    Menu {
                        ForEach(providers) { action in Button(action.title) { workspace.perform(action, item: "") } }
                    } label: {
                        HStack(spacing: 6) {
                            Image(systemName: "person.badge.plus")
                                .font(.caption)
                            Text("Connect Another Account…")
                        }
                    }
                    .fixedSize()
                }
            }
        }
    }
}
