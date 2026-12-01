import SwiftUI

struct CommandButton: View {
    let action: Action
    var prominent = false
    var iconOnly = false
    let perform: (Action) -> Void

    private var button: some View {
        Button(role: action.dataLossNotice == nil ? nil : .destructive) {
            perform(action)
        } label: {
            if let icon = action.icon {
                if iconOnly {
                    Label(action.commandTitle, systemImage: ComponentSymbol.name(icon)).labelStyle(.iconOnly)
                } else {
                    Label(action.commandTitle, systemImage: ComponentSymbol.name(icon))
                }
            } else {
                Text(action.commandTitle)
            }
        }
    }

    var body: some View {
        Group {
            if prominent { button.buttonStyle(.borderedProminent) } else { button.buttonStyle(.bordered) }
        }.disabled(!action.enabled)
    }
}
