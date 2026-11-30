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
            .frame(minWidth: 520, minHeight: 340)
            .onAppear { workspace.start() }
            .workspaceSheet(workspace)
        }
    }
}

private struct UtilityContent: View {
    let workspace: WorkspaceSession
    let surface: String
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            if surface == "diagnostics" {
                Picker("Diagnostics", selection: Binding(get: { workspace.page ?? "" }, set: workspace.openPage)) {
                    ForEach(workspace.destinations) { Text($0.title).tag($0.id) }
                }.pickerStyle(.segmented)
            } else {
                TextField("Search operations", text: Binding(get: { workspace.search }, set: workspace.filterText))
                    .textFieldStyle(.roundedBorder)
            }
            HSplitView {
                WorkspaceCollection(workspace: workspace, activate: {}).frame(minWidth: 160)
                WorkspaceDetail(workspace: workspace).frame(minWidth: 240)
            }
            if !workspace.pageActions.isEmpty {
                Menu(workspace.page == "account" ? "Account" : "Add Source") {
                    ForEach(workspace.pageActions) { action in
                        Button(action.commandTitle) { workspace.perform(action, item: "") }
                    }
                }
            }
            if workspace.busy {
                HStack {
                    ProgressView().controlSize(.small)
                    Text("Working…")
                    if workspace.submitting { Button("Cancel") { workspace.cancel() } }
                }
            }
            if !workspace.notice.isEmpty { Text(workspace.notice).textSelection(.enabled) }
        }.padding()
    }
}

extension View {
    func workspaceSheet(_ workspace: WorkspaceSession) -> some View {
        sheet(item: Binding(get: { workspace.form }, set: { if $0 == nil { workspace.dismissForm() } })) { request in
            WorkspaceForm(form: request, workspace: workspace)
        }
    }
}
