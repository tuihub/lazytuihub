import SwiftUI

extension Item {
    var sources: String { shelf?.sources ?? "" }
    var minutes: Int { shelf?.minutes ?? -1 }
    var played: Date { timestamp(shelf?.lastPlayed) ?? .distantPast }
    var year: String { String((shelf?.release ?? "").prefix(4)) }
    var duration: String {
        minutes >= 0
            ? Duration.seconds(minutes * 60).formatted(.units(allowed: [.hours, .minutes], width: .abbreviated)) : "—"
    }
}

func timestamp(_ value: String?) -> Date? {
    guard let value else { return nil }
    return (try? Date.ISO8601FormatStyle(includingFractionalSeconds: true).parse(value))
        ?? (try? Date.ISO8601FormatStyle().parse(value))
}

struct WorkspaceCollection: View {
    let workspace: WorkspaceSession
    let activate: () -> Void
    @State private var order = [KeyPathComparator(\Item.title, comparator: .localizedStandard)]
    private var key: Binding<String?> {
        Binding(get: { workspace.selectedItem }, set: { if let id = $0 { workspace.select([id]) } })
    }

    var body: some View {
        Group {
            if workspace.presentation == "shelf" {
                VStack(spacing: 0) {
                    if !workspace.search.isEmpty, let total = workspace.total {
                        Text("“" + workspace.search + "” · " + total.formatted() + " results").font(.callout)
                            .foregroundStyle(.secondary).padding(.horizontal, 20).padding(.vertical, 8).frame(
                                maxWidth: .infinity, alignment: .leading)
                        Divider()
                    }
                    if workspace.tableView { table } else { GameShelf(workspace: workspace, activate: activate) }
                }
            } else if workspace.multiple {
                List(workspace.visibleRows, selection: Binding(get: { workspace.selection }, set: workspace.select)) {
                    row in cell(row)
                }
            } else {
                List(workspace.visibleRows, selection: key) { row in cell(row) }
                    .onKeyPress(.return) {
                        guard workspace.selectedItem != nil else { return .ignored }
                        activate()
                        return .handled
                    }
            }
        }.accessibilityLabel("Items").overlay {
            if workspace.visibleRows.isEmpty { WorkspaceEmpty(workspace: workspace) }
        }
    }
    private func cell(_ row: Item) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            if let byline = row.byline {
                HStack(spacing: 5) {
                    Circle().fill(byline.unread ? Color.accentColor : .clear).frame(width: 6, height: 6)
                    Text(byline.source).lineLimit(1)
                    Spacer()
                    if let time = timestamp(byline.published) { Text(time, style: .relative) }
                }.font(.caption).foregroundStyle(.secondary)
            }
            Text(row.title).font(.system(size: 13, weight: row.byline?.unread == false ? .regular : .semibold))
                .lineLimit(2)
            if !row.subtitle.isEmpty { Text(row.subtitle).foregroundStyle(.secondary).font(.callout).lineLimit(2) }
            if let progress = row.progress { ProgressView(value: progress) }
        }.padding(.vertical, row.byline == nil ? 2 : 6).frame(maxWidth: .infinity, alignment: .leading)
            .contentShape(Rectangle()).tag(row.id)
            .simultaneousGesture(
                TapGesture().onEnded {
                    if !workspace.multiple {
                        workspace.select([row.id])
                        activate()
                    }
                }
            ).onAppear { workspace.prefetch(row) }
    }
    private var table: some View {
        Table(workspace.visibleRows.sorted(using: order), selection: key, sortOrder: $order) {
            TableColumn("Title", value: \.title)
            TableColumn("Status", value: \.subtitle)
            TableColumn("Sources", value: \.sources)
            TableColumn("Playtime", value: \.minutes) { row in
                Text(row.duration).monospacedDigit().frame(maxWidth: .infinity, alignment: .trailing)
            }
            TableColumn("Last played", value: \.played) { row in
                Text(row.played == .distantPast ? "—" : row.played.formatted(date: .abbreviated, time: .omitted))
            }
            TableColumn("Year", value: \.year)
        }.contextMenu(forSelectionType: String.self) { _ in
        } primaryAction: { ids in
            if let id = ids.first {
                workspace.select([id])
                activate()
            }
        }
    }
}
