import SwiftUI

struct CollectionRowLabel: View {
    let row: Item
    var usesAccentSelection = false
    var body: some View {
        VStack(alignment: .leading, spacing: row.byline == nil ? 3 : 5) {
            if let byline = row.byline {
                HStack(spacing: 5) {
                    if byline.unread {
                        Circle()
                            .fill(usesAccentSelection ? Color.white.opacity(0.95) : Color.accentColor)
                            .frame(width: 6, height: 6)
                            .accessibilityHidden(true)
                    }
                    Text(byline.source)
                        .lineLimit(1)
                    Spacer(minLength: 8)
                    if let date = TimestampFormatting.parse(byline.published) {
                        Text(TimestampFormatting.listLabel(for: date))
                            .monospacedDigit()
                    }
                }
                .font(.system(size: 11.5))
                .foregroundStyle(.secondary)
            }
            Text(row.title)
                .font(.system(size: 13, weight: row.byline?.unread == false ? .regular : .semibold))
                .lineSpacing(2)
                .lineLimit(2)
            if !row.subtitle.isEmpty {
                Text(row.subtitle)
                    .font(.system(size: 12))
                    .foregroundStyle(.secondary)
                    .lineSpacing(1.5)
                    .lineLimit(2)
            }
            if let progress = row.progress {
                ProgressView(value: progress)
                    .padding(.top, 2)
            }
        }
        .padding(.vertical, row.byline == nil ? 4 : 8)
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

struct ComponentList: View {
    struct Data: Decodable {
        let id, title: String
        let items: [Item]
        let selected: [String]
        let multiple: Bool
    }
    let data: Data
    let workspace: WorkspaceSession
    var body: some View {
        Group {
            if data.multiple {
                List(data.items, selection: Binding(get: { Set(data.selected) }, set: { update($0.sorted()) })) { row in
                    CollectionRowLabel(row: row).tag(row.id)
                }
            } else {
                List(
                    data.items, selection: Binding(get: { data.selected.first }, set: { update($0.map { [$0] } ?? []) })
                ) { row in
                    CollectionRowLabel(row: row).tag(row.id)
                }
            }
        }.frame(minHeight: 160).accessibilityLabel(data.title)
    }
    private func update(_ ids: [String]) {
        if let bytes = try? JSONEncoder().encode(ids) {
            workspace.setFilter(data.id, value: String(decoding: bytes, as: UTF8.self))
        }
    }
}
