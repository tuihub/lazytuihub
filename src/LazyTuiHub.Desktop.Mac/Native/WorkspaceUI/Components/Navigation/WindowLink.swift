import SwiftUI

struct WindowLinkButton: View {
    let title, key: String
    let initialAction: String?
    let workspace: WorkspaceSession
    @Environment(\.openWindow) private var openWindow
    var body: some View {
        Button(title, systemImage: "macwindow") {
            if let page = workspace.page {
                openWindow(
                    value: ComponentWindowRoute(
                        parent: workspace.surface, page: page, key: key, title: title, initialAction: initialAction)
                )
            }
        }
    }
}
