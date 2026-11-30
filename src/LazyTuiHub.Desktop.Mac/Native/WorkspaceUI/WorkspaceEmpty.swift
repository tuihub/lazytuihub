import SwiftUI

struct WorkspaceEmpty: View {
    let workspace: WorkspaceSession
    @Environment(\.openSettings) private var openSettings
    var body: some View {
        VStack(spacing: 12) {
            if workspace.loading {
                ProgressView().controlSize(.small)
            } else {
                Image(systemName: symbol).font(.system(size: 30)).foregroundStyle(.tertiary)
                Text(heading).font(.title3.bold())
                if !workspace.empty.isEmpty && workspace.search.isEmpty {
                    Text(workspace.empty).foregroundStyle(.secondary)
                }
                if workspace.search.isEmpty {
                    if let target = workspace.emptyAction,
                        let action = workspace.pageActions.first(where: { $0.id == target.id })
                    {
                        Button(target.title) { workspace.perform(action, item: "") }.buttonStyle(.borderedProminent)
                            .controlSize(.large)
                    } else if workspace.presentation == "shelf" {
                        HStack {
                            ForEach(workspace.settingsLinks) { link in
                                Button(link.title) {
                                    workspace.showSettings(link)
                                    openSettings()
                                }
                            }
                        }
                    }
                }
            }
        }.frame(maxWidth: 360).multilineTextAlignment(.center).padding(20)
    }
    private var heading: String {
        if !workspace.search.isEmpty { return "No results for “" + workspace.search + "”." }
        if let target = workspace.emptyAction {
            return target.id == "subscribe" ? "No subscriptions yet" : "Couldn’t fetch this subscription"
        }
        return workspace.presentation == "shelf" ? "No games in this view" : "No articles in this view"
    }
    private var symbol: String {
        if !workspace.search.isEmpty { return "magnifyingglass" }
        return workspace.presentation == "stream" ? "dot.radiowaves.left.and.right" : "gamecontroller"
    }
}
