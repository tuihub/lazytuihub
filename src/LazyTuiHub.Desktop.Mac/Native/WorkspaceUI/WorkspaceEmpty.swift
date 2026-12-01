import SwiftUI

struct WorkspaceEmpty: View {
    let workspace: WorkspaceSession
    @Environment(\.openSettings) private var openSettings

    var body: some View {
        VStack(spacing: 12) {
            if workspace.loading {
                ProgressView()
                    .controlSize(.small)
            } else {
                EmptySurface(
                    title: heading, description: workspace.search.isEmpty ? workspace.empty : "", symbol: symbol
                ) {
                    if workspace.search.isEmpty { emptyActions }
                }
            }
        }
        .frame(maxWidth: 360)
        .multilineTextAlignment(.center)
        .padding(24)
    }

    @ViewBuilder
    private var emptyActions: some View {
        if let target = workspace.emptyAction,
            let action = workspace.pageActions.first(where: { $0.id == target.id })
        {
            Button(target.title) { workspace.perform(action, item: "") }
                .buttonStyle(.borderedProminent)
                .controlSize(.large)
        } else if workspace.surfaceKind == .games && !workspace.settingsLinks.isEmpty {
            HStack(spacing: 10) {
                ForEach(Array(workspace.settingsLinks.enumerated()), id: \.element.id) { index, link in
                    if index == 0 {
                        Button(link.title) {
                            workspace.showSettings(link)
                            openSettings()
                        }
                        .buttonStyle(.borderedProminent)
                        .controlSize(.large)
                    } else {
                        Button(link.title) {
                            workspace.showSettings(link)
                            openSettings()
                        }
                        .buttonStyle(.bordered)
                        .controlSize(.large)
                    }
                }
            }
        }
    }

    private var heading: String {
        if !workspace.search.isEmpty { return "No results for “" + workspace.search + "”." }
        if let target = workspace.emptyAction {
            return target.id == "subscribe" ? "No subscriptions yet" : "Couldn’t fetch this subscription"
        }
        return workspace.surfaceKind == .games ? "No games in this view" : "No articles in this view"
    }

    private var symbol: String {
        if !workspace.search.isEmpty { return "magnifyingglass" }
        return workspace.surfaceKind == .reader ? "dot.radiowaves.left.and.right" : "gamecontroller"
    }
}
