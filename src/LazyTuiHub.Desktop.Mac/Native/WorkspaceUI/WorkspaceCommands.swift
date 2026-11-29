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

struct WorkspaceCommands: Commands {
    let workspace: WorkspaceSession
    var body: some Commands {
        CommandGroup(after: .textEditing) {
            Button("Find…") {
                NSApp.mainWindow?.toolbar?.isVisible = true
                workspace.findRequest += 1
            }.keyboardShortcut("f").disabled(
                workspace.page == nil || workspace.customPage != nil || workspace.form != nil)
        }
        CommandGroup(after: .toolbar) {
            Button("Reload") { workspace.load() }.keyboardShortcut("r").disabled(!workspace.canReload)
        }
        CommandMenu("Actions") {
            ForEach(workspace.commands) { command in WorkspaceCommandButton(command: command) }
        }
    }
}

extension Choice {
    var symbol: String {
        switch icon {
        case "ActionIconBook": "book"
        case "ActionIconGames": "gamecontroller"
        case "ActionIconSearch": "magnifyingglass"
        case "ActionIconAccount": "person.crop.circle"
        default: "square.grid.2x2"
        }
    }
}
