import SwiftUI

struct CodeView: View {
    let source: String
    let title: String
    @State private var expanded = false
    @State private var copied = false

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                Button {
                    expanded.toggle()
                } label: {
                    Label(title, systemImage: expanded ? "chevron.down" : "chevron.right")
                }.buttonStyle(.plain).accessibilityValue(expanded ? "Expanded" : "Collapsed")
                Spacer()
                Button(copied ? "Copied" : "Copy code", systemImage: copied ? "checkmark" : "document.on.document") {
                    NSPasteboard.general.clearContents()
                    copied = NSPasteboard.general.setString(source, forType: .string)
                }.buttonStyle(.borderless)
            }.font(.callout)
            if expanded {
                ScrollView(.horizontal) {
                    Text(verbatim: source).font(.system(.callout, design: .monospaced))
                        .textSelection(.enabled).fixedSize(horizontal: true, vertical: false).padding(10)
                }.background(.background, in: RoundedRectangle(cornerRadius: 5))
            }
        }.onChange(of: source) { copied = false }
    }
}
