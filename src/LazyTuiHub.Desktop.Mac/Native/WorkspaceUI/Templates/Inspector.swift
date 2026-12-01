import SwiftUI

struct Inspector: Decodable { let actions: ActionGroup }

struct InspectorView: View {
    let workspace: WorkspaceSession
    let detail: Detail
    let compact: Bool
    @FocusState private var editing: Bool

    private var row: Item? { workspace.selectedRow }

    private var aliasesText: String? {
        guard let row else { return nil }
        let values = (row.shelf?.aliases ?? []).filter { $0.caseInsensitiveCompare(row.title) != .orderedSame }
        return values.isEmpty ? nil : values.joined(separator: " · ")
    }

    private var activityText: String? {
        guard let row else { return nil }
        let parts = [
            row.minutes >= 0 ? row.duration : nil,
            TimestampFormatting.parse(row.shelf?.lastPlayed).map {
                "Last played " + TimestampFormatting.relativeNamed(for: $0)
            },
        ].compactMap { $0 }
        return parts.isEmpty ? nil : parts.joined(separator: " · ")
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            header
            Divider()
            RecordSectionList(
                workspace: workspace,
                sections: detail.sections ?? [],
                categories: row?.shelf?.categories ?? []
            )
            if !detail.text.isEmpty {
                Text(detail.text)
                    .font(.system(size: 12.5))
                    .lineSpacing(4)
                    .foregroundStyle(.secondary)
                    .textSelection(.enabled)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(compact ? 20 : 16)
        .onChange(of: workspace.focusListRequest) {
            editing = true
        }
    }

    private var header: some View {
        HStack(alignment: .top, spacing: 14) {
            if let row {
                Cover(row: row, compact: true)
                    .frame(width: 76)
            }
            VStack(alignment: .leading, spacing: 5) {
                Text(detail.title)
                    .font(.system(size: 19, weight: .bold))
                    .lineLimit(3)
                    .accessibilityAddTraits(.isHeader)
                if let aliasesText {
                    Text(aliasesText)
                        .font(.system(size: 12.5))
                        .foregroundStyle(.secondary)
                        .lineLimit(2)
                }
                if let activityText {
                    Text(activityText)
                        .font(.system(size: 12))
                        .monospacedDigit()
                        .foregroundStyle(.secondary)
                }
                headerActions
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
    }

    @ViewBuilder
    private var headerActions: some View {
        if let id = workspace.selectedItem {
            let actions = detail.actions ?? []
            let group =
                detail.inspector?.actions
                ?? ActionGroup(
                    primary: actions.first, frequent: actions.dropFirst().first, more: Array(actions.dropFirst(2)))
            ActionGroupView(group: group, prominent: true, primaryFocus: $editing) {
                workspace.perform($0, item: id)
            }
            .controlSize(.small)
            .disabled(!workspace.canAct)
        }
    }
}
