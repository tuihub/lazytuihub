import SwiftUI

extension Item {
    var sources: String { shelf?.sources ?? "" }
    var minutes: Int { shelf?.minutes ?? -1 }
    var played: Date { TimestampFormatting.parse(shelf?.lastPlayed) ?? .distantPast }
    var year: String { String((shelf?.release ?? "").prefix(4)) }
    var duration: String {
        minutes >= 0
            ? Duration.seconds(minutes * 60).formatted(.units(allowed: [.hours, .minutes], width: .abbreviated)) : "—"
    }
}

struct WorkspaceCollection: View {
    let workspace: WorkspaceSession
    var isFocused = false
    let activate: () -> Void
    @State private var order = [KeyPathComparator(\Item.title, comparator: .localizedStandard)]

    private var singleSelection: Binding<String?> {
        Binding(get: { workspace.selectedItem }, set: { if let id = $0 { workspace.select([id]) } })
    }

    var body: some View {
        Group {
            if workspace.surfaceKind == .games {
                gamesCollection
            } else if workspace.multiple {
                List(workspace.visibleRows, selection: Binding(get: { workspace.selection }, set: workspace.select)) {
                    row in
                    CollectionRow(
                        row: row, multiple: true, isListFocused: isFocused, workspace: workspace, activate: activate
                    )
                }
            } else {
                List(workspace.visibleRows, selection: singleSelection) { row in
                    CollectionRow(
                        row: row, multiple: false, isListFocused: isFocused, workspace: workspace, activate: activate
                    )
                }
                .onKeyPress(.return) {
                    guard workspace.selectedItem != nil else { return .ignored }
                    activate()
                    return .handled
                }
            }
        }
        .accessibilityLabel("Items")
        .overlay {
            if workspace.visibleRows.isEmpty {
                WorkspaceEmpty(workspace: workspace)
            }
        }
    }

    private var gamesCollection: some View {
        VStack(spacing: 0) {
            if !workspace.search.isEmpty, let total = workspace.total {
                HStack(spacing: 8) {
                    Text(
                        "Matching “\(workspace.search)” · \(total.formatted()) \(total == 1 ? "result" : "results")"
                    )
                    .font(.caption.weight(.medium))
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
                    Spacer(minLength: 8)
                    Text("Esc to clear")
                        .font(.caption)
                        .foregroundStyle(.tertiary)
                }
                .padding(.horizontal, 20)
                .padding(.vertical, 8)
                Divider()
            }
            if workspace.tableView {
                gamesTable
            } else {
                GameShelf(workspace: workspace, activate: activate)
            }
        }
    }

    private var gamesTable: some View {
        Table(workspace.visibleRows.sorted(using: order), selection: singleSelection, sortOrder: $order) {
            TableColumn("Title", value: \.title) { row in
                Text(row.title)
                    .font(.system(size: 13, weight: .medium))
                    .lineLimit(1)
            }
            .width(min: 160, ideal: 240)
            TableColumn("Status", value: \.subtitle) { row in
                Text(row.subtitle)
                    .foregroundStyle(row.shelf?.needsMatch == true ? AnyShapeStyle(.orange) : AnyShapeStyle(.secondary))
                    .lineLimit(1)
            }
            .width(min: 100, ideal: 130)
            TableColumn("Sources", value: \.sources) { row in
                Text(row.sources.isEmpty ? "—" : row.sources)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }
            .width(min: 90, ideal: 120)
            TableColumn("Playtime", value: \.minutes) { row in
                Text(row.duration)
                    .monospacedDigit()
                    .foregroundStyle(row.minutes >= 0 ? .primary : .tertiary)
                    .frame(maxWidth: .infinity, alignment: .trailing)
            }
            .width(min: 72, ideal: 84, max: 110)
            TableColumn("Last played", value: \.played) { row in
                Text(row.played == .distantPast ? "—" : row.played.formatted(date: .abbreviated, time: .omitted))
                    .monospacedDigit()
                    .foregroundStyle(row.played == .distantPast ? .tertiary : .secondary)
            }
            .width(min: 90, ideal: 110, max: 140)
            TableColumn("Year", value: \.year) { row in
                Text(row.year.isEmpty ? "—" : row.year)
                    .monospacedDigit()
                    .foregroundStyle(row.year.isEmpty ? .tertiary : .secondary)
            }
            .width(min: 50, ideal: 60, max: 76)
        }
        .contextMenu(forSelectionType: String.self) { _ in
        } primaryAction: { ids in
            if let id = ids.first {
                workspace.select([id])
                activate()
            }
        }
    }
}

private struct CollectionRow: View {
    let row: Item
    let multiple: Bool
    let isListFocused: Bool
    let workspace: WorkspaceSession
    let activate: () -> Void
    @Environment(\.controlActiveState) private var controlActiveState

    private var isSelected: Bool { workspace.selection.contains(row.id) }
    private var usesAccentSelection: Bool { isSelected && isListFocused && controlActiveState == .key }

    var body: some View {
        CollectionRowLabel(row: row, usesAccentSelection: usesAccentSelection)
            .contentShape(Rectangle())
            .tag(row.id)
            .simultaneousGesture(
                TapGesture().onEnded {
                    if !multiple {
                        workspace.select([row.id])
                        activate()
                    }
                }
            )
            .onAppear { workspace.prefetch(row) }
    }
}
