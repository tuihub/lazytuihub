import SwiftUI

struct RecordCard: View {
    let record: Record
    let workspace: WorkspaceSession
    var prominentDisconnectedAction = false
    var controlSize: ControlSize = .small

    private var lines: [String] {
        record.text.components(separatedBy: "\n").filter { !$0.isEmpty }
    }

    var body: some View {
        if record.status == "confirmed" || record.status == "possible" {
            CrossCatalogBadge(record: record)
        } else {
            row
        }
    }

    private var row: some View {
        HStack(spacing: 10) {
            leadingVisual
                .frame(width: 20, alignment: .center)
            VStack(alignment: .leading, spacing: 2.5) {
                Text(record.title)
                    .font(.system(size: 13, weight: .semibold))
                    .lineLimit(1)
                    .truncationMode(.middle)
                    .help(record.title)
                ForEach(Array(lines.enumerated()), id: \.offset) { _, line in
                    Text(line)
                        .font(.system(size: 11.5))
                        .foregroundStyle(.secondary)
                        .lineLimit(1)
                        .truncationMode(.middle)
                        .help(line)
                        .textSelection(.enabled)
                }
            }
            Spacer(minLength: 6)
            trailingActions
        }
        .disabled(!workspace.canAct)
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .background(.quaternary.opacity(0.42), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
        .overlay {
            RoundedRectangle(cornerRadius: 9, style: .continuous)
                .strokeBorder(.primary.opacity(0.07), lineWidth: 0.5)
        }
        .controlSize(controlSize)
    }

    @ViewBuilder
    private var leadingVisual: some View {
        if let connected = record.connected {
            Circle()
                .fill(connected ? Color.green : Color.secondary.opacity(0.6))
                .frame(width: 8, height: 8)
                .accessibilityLabel(connected ? "Connected" : "Not connected")
        } else if let icon = record.icon {
            Image(systemName: ComponentSymbol.name(icon))
                .font(.system(size: 14))
                .foregroundStyle(.secondary)
        }
    }

    @ViewBuilder
    private var trailingActions: some View {
        if let actions = record.actions, let first = actions.first {
            ActionGroupView(
                group: ActionGroup(primary: first, frequent: nil, more: Array(actions.dropFirst())),
                prominent: prominentDisconnectedAction && record.connected == false
            ) {
                workspace.perform($0, item: record.id)
            }
        }
    }
}

private struct CrossCatalogBadge: View {
    let record: Record

    private var isUnique: Bool {
        record.status == "confirmed"
    }

    private var tint: Color {
        isUnique ? .accentColor : .orange
    }

    var body: some View {
        HStack(spacing: 8) {
            Image(systemName: "link")
                .font(.system(size: 12, weight: .semibold))
                .foregroundStyle(tint)
            VStack(alignment: .leading, spacing: 2) {
                Text(record.title)
                    .font(.system(size: 11.5, weight: .semibold))
                    .foregroundStyle(tint)
                if !record.text.isEmpty {
                    Text(record.text)
                        .font(.system(size: 12))
                        .foregroundStyle(.primary)
                        .lineLimit(2)
                        .textSelection(.enabled)
                }
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 11)
        .padding(.vertical, 8)
        .background(tint.opacity(0.11), in: RoundedRectangle(cornerRadius: 8, style: .continuous))
        .overlay {
            RoundedRectangle(cornerRadius: 8, style: .continuous)
                .strokeBorder(tint.opacity(0.22), lineWidth: 0.75)
        }
    }
}
