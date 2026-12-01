import SwiftUI

struct ComponentPicker: View {
    let field: Field
    let style: String
    let workspace: WorkspaceSession
    var body: some View {
        switch style {
        case "Radio": picker.pickerStyle(.radioGroup)
        case "Segmented": picker.pickerStyle(.segmented)
        default: picker
        }
    }
    private var picker: some View {
        Picker(
            field.title,
            selection: Binding(
                get: { field.value ?? field.choices?.first?.id ?? "" },
                set: { workspace.setFilter(field.id, value: $0) }
            )
        ) {
            ForEach(field.choices ?? []) { choice in
                Group {
                    if let icon = choice.icon {
                        if style == "Segmented" {
                            Label(choice.title, systemImage: ComponentSymbol.name(icon)).labelStyle(.iconOnly)
                        } else {
                            Label(choice.title, systemImage: ComponentSymbol.name(icon))
                        }
                    } else {
                        Text(choice.title)
                    }
                }.tag(choice.id)
            }
        }.fixedSize()
    }
}
