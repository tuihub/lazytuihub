import SwiftUI

struct ActionGroup: Decodable {
    let primary, frequent: Action?
    let more: [Action]
}

struct ActionGroupView: View {
    let group: ActionGroup
    let prominent: Bool
    var primaryFocus: FocusState<Bool>.Binding?
    let perform: (Action) -> Void

    var body: some View {
        ViewThatFits(in: .horizontal) {
            buttons(includeFrequent: true).fixedSize()
            buttons(includeFrequent: false)
        }
    }

    private func buttons(includeFrequent: Bool) -> some View {
        HStack(spacing: 6) {
            if let primary = group.primary {
                let button = CommandButton(action: primary, prominent: prominent, perform: perform)
                if let primaryFocus { button.focused(primaryFocus) } else { button }
            }
            if includeFrequent, let frequent = group.frequent {
                CommandButton(action: frequent, perform: perform)
            }
            let overflow = (includeFrequent ? [] : [group.frequent].compactMap { $0 }) + group.more
            if !overflow.isEmpty {
                Menu {
                    ForEach(overflow) { action in
                        Button(action.commandTitle) { perform(action) }.disabled(!action.enabled)
                    }
                } label: {
                    Image(systemName: "ellipsis")
                }
                .menuIndicator(.hidden)
                .fixedSize()
                .accessibilityLabel("More actions")
            }
        }
    }
}
