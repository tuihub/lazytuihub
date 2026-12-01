import SwiftUI

struct FeedbackContent: Decodable {
    let title: String
    let message, description, tone, symbol: String?
    let action, secondaryAction: Action?
}

struct FeedbackView: View {
    let content: FeedbackContent
    let perform: (Action) -> Void
    var body: some View {
        if let message = content.message {
            NoticeSurface(tint: tone.0, symbol: tone.1, title: content.title, subtitle: message) { action }
        } else {
            EmptySurface(
                title: content.title, description: content.description ?? "",
                symbol: ComponentSymbol.name(content.symbol ?? "")
            ) {
                HStack {
                    if let primary = content.action {
                        CommandButton(action: primary, prominent: true, perform: perform)
                    }
                    if let secondary = content.secondaryAction {
                        CommandButton(action: secondary, perform: perform)
                    }
                }
            }
            .padding().frame(maxWidth: .infinity)
        }
    }
    @ViewBuilder private var action: some View {
        if let action = content.action {
            CommandButton(action: action, prominent: false, iconOnly: false, perform: perform)
        }
    }
    private var tone: (Color, String) {
        switch content.tone {
        case "Success": (.green, "checkmark.circle")
        case "Warning": (.orange, "exclamationmark.triangle")
        case "Error": (.red, "xmark.octagon")
        default: (.accentColor, "info.circle")
        }
    }
}
