import SwiftUI

struct WorkspaceCommand: Identifiable {
    let id, title: String
    let symbol: String?
    let isEnabled: () -> Bool
    let run: () -> Void
}

struct WorkspaceCommandButton: View {
    let command: WorkspaceCommand
    var body: some View {
        Group {
            if let icon = command.symbol {
                Button(command.title, systemImage: icon, action: command.run)
            } else {
                Button(command.title, action: command.run)
            }
        }
        .disabled(!command.isEnabled())
        .help(command.title)
    }
}

private struct ActiveWorkspace: FocusedValueKey { typealias Value = WorkspaceSession }
private struct BackCommand: FocusedValueKey { typealias Value = () -> Void }
extension FocusedValues {
    var activeWorkspace: WorkspaceSession? {
        get { self[ActiveWorkspace.self] }
        set { self[ActiveWorkspace.self] = newValue }
    }
    var workspaceBack: (() -> Void)? {
        get { self[BackCommand.self] }
        set { self[BackCommand.self] = newValue }
    }
}

struct WorkspaceCommands: Commands {
    @FocusedValue(\.workspaceBack) private var back
    let mainWorkspace: WorkspaceSession
    @FocusedValue(\.activeWorkspace) private var activeWorkspace
    private var workspace: WorkspaceSession { activeWorkspace ?? mainWorkspace }
    @Environment(\.openWindow) private var openWindow
    @Environment(\.openSettings) private var openSettings
    @Environment(\.openURL) private var openURL
    var body: some Commands {
        CommandGroup(after: .appSettings) {
            if let action = workspace.accountAction {
                Button(action == "login" ? "Sign In…" : "Sign Out") {
                    WorkspaceSession.requestAccount(action)
                    if action == "login" { openSettings() }
                }
            }
        }
        CommandGroup(replacing: .newItem) {
            if let action = workspace.pageActions.first(where: { $0.icon == "ActionIconAdd" }) {
                Button(action.commandTitle) { workspace.perform(action, item: "") }.keyboardShortcut("n")
            }
            if let link = workspace.settingsLinks.first(where: { $0.icon == "folder" }) {
                Button(link.title) {
                    workspace.showSettings(link)
                    openSettings()
                }.keyboardShortcut("o", modifiers: [.shift, .command])
            }
        }
        CommandMenu("Tools") {
            Button("Run Operation…") { openWindow(id: "operations") }.keyboardShortcut("k")
            Button("Diagnostics") { openWindow(id: "diagnostics") }
        }
        CommandGroup(after: .textEditing) {
            Button("Find…") {
                NSApp.mainWindow?.toolbar?.isVisible = true
                workspace.findRequest += 1
            }.keyboardShortcut("f").disabled(
                workspace.page == nil || workspace.customPage != nil || workspace.form != nil)
        }
        CommandGroup(after: .toolbar) {
            if let back { Button("Back", action: back).keyboardShortcut("[") }
            if workspace.presentation == "shelf" {
                Button("Show Inspector") { workspace.inspectorVisible.toggle() }.keyboardShortcut(
                    "i", modifiers: [.command, .option])
                Button("View as Grid") { workspace.tableView = false }.keyboardShortcut("1")
                Button("View as Table") { workspace.tableView = true }.keyboardShortcut("2")
            }
            Button("Reload") { workspace.load() }.keyboardShortcut("r").disabled(!workspace.canReload)
        }
        CommandMenu("Actions") {
            if workspace.presentation == "stream",
                let scope = workspace.filters.first(where: { $0.id == "search-scope" })
            {
                Menu("Search Scope") {
                    Picker(
                        "Search Scope",
                        selection: Binding(
                            get: { workspace.choices[scope.id] ?? scope.choices.first?.id ?? "" },
                            set: { workspace.setFilter(scope.id, value: $0) }
                        )
                    ) {
                        ForEach(scope.choices) { Text($0.title).tag($0.id) }
                    }
                }
            }
            ForEach(workspace.commands) { command in WorkspaceCommandButton(command: command) }
            if let page = workspace.page, let group = workspace.filters.first(where: { $0.sidebar == true }),
                group.choices.contains(where: { $0.copyValue != nil })
            {
                Menu("Manage Subscriptions") {
                    ForEach(group.choices.filter { $0.copyValue != nil }) { source in
                        Menu(source.title) {
                            ForEach(source.commands ?? []) { action in
                                Button(action.title) {
                                    workspace.openAction(page, filter: group.id, value: source.id, action: action.id)
                                }
                            }
                            if let address = source.copyValue {
                                Button("Copy Address") {
                                    NSPasteboard.general.clearContents()
                                    NSPasteboard.general.setString(address, forType: .string)
                                }
                            }
                        }
                    }
                }
            }
            if let url = workspace.detail?.link.flatMap(URL.init(string:)),
                ["http", "https"].contains(url.scheme ?? "")
            {
                Button("Open Original in Browser") { openURL(url) }.keyboardShortcut(
                    "b", modifiers: [.shift, .command])
            }
            ForEach(workspace.detail?.actions ?? []) { action in
                Button(action.commandTitle) {
                    if let id = workspace.selectedItem { workspace.perform(action, item: id) }
                }
                .keyboardShortcut(action.role == "edit" ? KeyboardShortcut("e") : nil).disabled(!workspace.canAct)
            }
        }
    }
}

extension Choice {
    var symbol: String {
        icon.map(ComponentSymbol.name) ?? "square.grid.2x2"
    }
}
