import SwiftUI

struct ConnectionBanner: View {
    let workspace: WorkspaceSession
    @Environment(\.openSettings) private var openSettings

    var body: some View {
        if workspace.connection == "signin" {
            NoticeSurface(
                tint: .accentColor,
                symbol: "person.crop.circle.badge.exclamationmark",
                title: "Sign in to reconnect",
                subtitle: "Session expired for \(workspace.location). Your current reading position is preserved."
            ) {
                Button("Sign In…") {
                    WorkspaceSession.requestAccount("login")
                    openSettings()
                }
                .buttonStyle(.borderedProminent)
                .controlSize(.small)
            }
        } else if workspace.connection == "offline" {
            NoticeSurface(
                tint: .orange,
                symbol: "wifi.slash",
                title: "Workspace offline",
                subtitle: "Unable to reach \(workspace.location). Loaded items remain readable."
            ) {
                Button("Retry") { workspace.load() }
                    .buttonStyle(.bordered)
                    .controlSize(.small)
            }
        }
    }

}

struct WorkspaceStatusToast: View {
    let notice: String
    var retryTitle = "Retry"
    let onRetry: (() -> Void)?
    let onDismiss: () -> Void

    var body: some View {
        if !notice.isEmpty {
            HStack(spacing: 8) {
                Text(notice)
                    .font(.caption)
                    .foregroundStyle(.primary)
                    .lineLimit(2)
                    .textSelection(.enabled)
                if let onRetry {
                    Button(retryTitle, action: onRetry)
                        .buttonStyle(.bordered)
                        .controlSize(.mini)
                }
                Button("Dismiss", systemImage: "xmark", action: onDismiss)
                    .labelStyle(.iconOnly)
                    .buttonStyle(.plain)
                    .font(.caption2.weight(.semibold))
                    .foregroundStyle(.secondary)
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 7)
            .background(.regularMaterial, in: Capsule())
            .overlay {
                Capsule().strokeBorder(.primary.opacity(0.10), lineWidth: 0.5)
            }
            .shadow(color: .black.opacity(0.08), radius: 8, y: 2)
            .padding(.horizontal, 16)
            .padding(.bottom, 12)
            .transition(.move(edge: .bottom).combined(with: .opacity))
        }
    }
}

struct ComponentToast: View {
    let message: String
    let retry: Action?
    let perform: (Action) -> Void
    @State private var visible = true
    var body: some View {
        if visible {
            WorkspaceStatusToast(
                notice: message, retryTitle: retry?.title ?? "Retry",
                onRetry: retry.map { action in { perform(action) } }, onDismiss: { visible = false })
        } else {
            Button("Show toast") { visible = true }
        }
    }
}
