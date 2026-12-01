import SwiftUI

struct ComponentWindowRoute: Codable, Hashable {
    let parent, page, key, title: String
    let initialAction: String?
}

struct ComponentWindow: View {
    let route: ComponentWindowRoute
    @State private var session: WorkspaceSession?

    var body: some View {
        Group {
            if let session, session.presentation == "settings" {
                WorkspaceSettings(workspace: session).workspaceSheet(session)
                    .focusedSceneValue(\.activeWorkspace, session)
            } else if let session {
                WorkspaceView(workspace: session)
            } else {
                ProgressView()
            }
        }
        .frame(minWidth: 560, minHeight: 420)
        .onAppear {
            guard session == nil, let parent = WorkspaceSession.sessions[route.parent] else { return }
            let child = parent.makeWindow(UUID().uuidString)
            WorkspaceSession.sessions[child.surface] = child
            session = child
            child.openWindow(route)
        }
        .onDisappear {
            if let session {
                session.closeWindow()
                WorkspaceSession.sessions.removeValue(forKey: session.surface)
            }
            session = nil
        }
    }
}
