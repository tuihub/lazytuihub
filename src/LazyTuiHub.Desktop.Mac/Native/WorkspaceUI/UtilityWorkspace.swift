import SwiftUI

struct UtilityWorkspace: View {
    let surface: String

    var body: some View {
        if let workspace = WorkspaceSession.sessions[surface] {
            Group {
                if surface == "settings" {
                    WorkspaceSettings(workspace: workspace)
                } else {
                    UtilityContent(workspace: workspace, surface: surface)
                }
            }
            .frame(minWidth: 540, minHeight: 380)
            .onAppear { workspace.start() }
            .workspaceSheet(workspace)
        }
    }
}

private struct UtilityContent: View {
    let workspace: WorkspaceSession
    let surface: String

    var body: some View {
        VStack(spacing: 0) {
            headerBar
            Divider()
            HSplitView {
                WorkspaceCollection(workspace: workspace, activate: {})
                    .frame(minWidth: 200, idealWidth: 240, maxWidth: 320)
                WorkspaceDetail(workspace: workspace)
                    .frame(minWidth: 280, maxWidth: .infinity)
            }
            if workspace.busy || !workspace.notice.isEmpty || !workspace.pageActions.isEmpty {
                Divider()
                footerBar
            }
        }
    }

    private var headerBar: some View {
        HStack(spacing: 12) {
            if surface == "diagnostics" {
                Picker("Diagnostics", selection: Binding(get: { workspace.page ?? "" }, set: workspace.openPage)) {
                    ForEach(workspace.destinations) { Text($0.title).tag($0.id) }
                }
                .labelsHidden()
                .pickerStyle(.segmented)
                .frame(maxWidth: 420)
                Spacer()
            } else {
                HStack(spacing: 8) {
                    Image(systemName: "magnifyingglass")
                        .foregroundStyle(.secondary)
                    TextField(
                        "Search operations…",
                        text: Binding(get: { workspace.search }, set: workspace.filterText)
                    )
                    .textFieldStyle(.plain)
                    if !workspace.search.isEmpty {
                        Button {
                            workspace.filterText("")
                        } label: {
                            Image(systemName: "xmark.circle.fill")
                                .foregroundStyle(.tertiary)
                        }
                        .buttonStyle(.plain)
                        .accessibilityLabel("Clear search")
                    }
                }
                .padding(.horizontal, 10)
                .padding(.vertical, 6)
                .background(
                    Color(nsColor: .textBackgroundColor),
                    in: RoundedRectangle(cornerRadius: 8, style: .continuous)
                )
                .overlay {
                    RoundedRectangle(cornerRadius: 8, style: .continuous)
                        .strokeBorder(.primary.opacity(0.14), lineWidth: 0.75)
                }
            }
        }
        .padding(.horizontal, 16)
        .padding(.vertical, 12)
    }

    private var footerBar: some View {
        HStack(spacing: 10) {
            if !workspace.pageActions.isEmpty {
                Menu(workspace.page == "account" ? "Account" : "Add Source") {
                    ForEach(workspace.pageActions) { action in
                        Button(action.commandTitle) { workspace.perform(action, item: "") }
                    }
                }
                .fixedSize()
            }
            if workspace.busy {
                ProgressView().controlSize(.small)
                Text("Working…")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                if workspace.submitting {
                    Button("Cancel") { workspace.cancel() }
                        .controlSize(.small)
                }
            }
            if !workspace.notice.isEmpty {
                Text(workspace.notice)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
                    .textSelection(.enabled)
            }
            Spacer()
        }
        .padding(.horizontal, 16)
        .padding(.vertical, 9)
    }
}

extension View {
    func workspaceSheet(_ workspace: WorkspaceSession) -> some View {
        sheet(item: Binding(get: { workspace.form }, set: { if $0 == nil { workspace.dismissForm() } })) { request in
            WorkspaceForm(form: request, workspace: workspace)
        }
    }
}
