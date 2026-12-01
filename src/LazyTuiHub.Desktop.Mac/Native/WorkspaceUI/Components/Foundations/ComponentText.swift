import SwiftUI

struct ComponentText: View {
    let text, style: String
    let symbol: String?
    var body: some View {
        HStack(spacing: 5) {
            if let symbol { Image(systemName: ComponentSymbol.name(symbol)) }
            Text(text).textSelection(.enabled)
        }
        .font(font)
        .foregroundStyle(Self.color(style))
    }
    private var font: Font {
        switch style {
        case "Title": .title.bold()
        case "Heading": .headline
        case "Caption": .caption
        case "Number": .body.monospacedDigit()
        default: .body
        }
    }
    static func color(_ style: String) -> Color {
        switch style {
        case "Positive": .green
        case "Warning": .orange
        case "Danger": .red
        case "Accent": .accentColor
        case "Caption": .secondary
        default: .primary
        }
    }
}
