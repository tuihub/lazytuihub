import SwiftUI

struct ComponentContainer<Content: View>: View {
    let title, style: String
    @ViewBuilder let content: Content
    @State private var open = false

    var body: some View {
        switch style {
        case "disclosure":
            DisclosureGroup(title, isExpanded: $open) { content.padding(.top, 5) }
        case "popover":
            Button(title) { open = true }.popover(isPresented: $open) { content.padding() }
        default:
            GroupBox {
                content.frame(maxWidth: .infinity, alignment: .leading).padding(4)
            } label: {
                Text(title)
            }
        }
    }
}
