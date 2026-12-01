import SwiftUI

struct CommandMenuView: View {
    let title: String
    let actions: [Action]
    let perform: (Action) -> Void

    var body: some View {
        Menu(title) {
            CommandItems(actions: actions, perform: perform)
        }.fixedSize()
    }
}

struct CommandItems: View {
    let actions: [Action]
    let perform: (Action) -> Void
    var body: some View {
        ForEach(actions) { action in
            Button(role: action.dataLossNotice == nil ? nil : .destructive) {
                perform(action)
            } label: {
                if let icon = action.icon {
                    Label(action.commandTitle, systemImage: ComponentSymbol.name(icon))
                } else {
                    Text(action.commandTitle)
                }
            }.disabled(!action.enabled)
        }
    }
}
