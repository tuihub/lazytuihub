import SwiftUI

extension Detail {
    var webURL: URL? {
        guard let link, let url = URL(string: link), ["https", "http"].contains(url.scheme ?? "") else { return nil }
        return url
    }
}

struct WorkspaceDetail: View {
    let workspace: WorkspaceSession
    var body: some View {
        if let custom = workspace.customDetail {
            PluginContent(view: custom).id(ObjectIdentifier(custom))
        } else if let detail = workspace.detail {
            ScrollView {
                if workspace.presentation == "stream" {
                    reading(detail)
                } else if workspace.presentation == "shelf" {
                    GameInspector(workspace: workspace, detail: detail)
                } else {
                    VStack(alignment: .leading, spacing: 12) {
                        Text(detail.title).font(.title3.bold()).accessibilityAddTraits(.isHeader)
                        Text(workspace.resultText ?? detail.text).textSelection(.enabled)
                        ForEach(detail.actions ?? []) { action in
                            Button(action.commandTitle) {
                                if let id = workspace.selectedItem { workspace.perform(action, item: id) }
                            }.disabled(!workspace.canAct)
                        }
                        WorkspaceRecords(workspace: workspace, sections: detail.sections ?? [])
                    }.frame(maxWidth: .infinity, alignment: .leading).padding(20)
                }
            }.id(workspace.selectedItem)
        } else {
            Color.clear.accessibilityHidden(true)
        }
    }
    private func reading(_ detail: Detail) -> some View {
        VStack(alignment: .leading, spacing: 16) {
            if let byline = detail.byline {
                HStack(spacing: 5) {
                    Text(byline.source)
                    if let time = timestamp(byline.published) {
                        Text("·")
                        Text(time.formatted(date: .abbreviated, time: .shortened))
                    }
                }.font(.subheadline.weight(.medium)).foregroundStyle(.secondary)
            }
            Text(detail.title).font(.system(size: 22, weight: .bold)).lineSpacing(3).accessibilityAddTraits(.isHeader)
            Divider()
            ForEach(Array((detail.blocks ?? []).enumerated()), id: \.offset) { _, block in ReadingBlock(block: block) }
            if let url = detail.webURL {
                Divider()
                Link(destination: url) { Label(url.absoluteString, systemImage: "arrow.up.right.square").lineLimit(2) }
                    .help(url.absoluteString).font(.callout)
            }
        }.textSelection(.enabled).frame(maxWidth: 560, alignment: .leading)
            .padding(.horizontal, 32).padding(.vertical, 24).frame(maxWidth: .infinity)
    }
}

private struct GameInspector: View {
    let workspace: WorkspaceSession
    let detail: Detail
    @FocusState private var editing: Bool
    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack(alignment: .top, spacing: 12) {
                if let row = workspace.visibleRows.first(where: { $0.id == workspace.selectedItem }) {
                    Cover(row: row).frame(width: 72)
                }
                VStack(alignment: .leading, spacing: 5) {
                    Text(detail.title).font(.title3.bold()).accessibilityAddTraits(.isHeader)
                    if let row = workspace.visibleRows.first(where: { $0.id == workspace.selectedItem }) {
                        if let aliases = row.shelf?.aliases?.filter({
                            $0.caseInsensitiveCompare(row.title) != .orderedSame
                        }), !aliases.isEmpty {
                            Text(aliases.joined(separator: " · ")).font(.callout).foregroundStyle(.secondary)
                        }
                        Text(
                            [
                                row.minutes >= 0 ? row.duration : nil,
                                timestamp(row.shelf?.lastPlayed).map {
                                    "Last played " + $0.formatted(.relative(presentation: .named))
                                },
                            ].compactMap { $0 }.joined(separator: " · ")
                        ).font(.caption).foregroundStyle(.secondary)
                    }
                    if let id = workspace.selectedItem, let actions = detail.actions, !actions.isEmpty {
                        ViewThatFits(in: .horizontal) {
                            HStack(spacing: 5) {
                                if let first = actions.first {
                                    Button(first.commandTitle) { workspace.perform(first, item: id) }.buttonStyle(
                                        .borderedProminent
                                    ).focused($editing)
                                }
                                if let second = actions.dropFirst().first {
                                    Button(second.commandTitle) { workspace.perform(second, item: id) }
                                }
                                more(Array(actions.dropFirst(2)), id)
                            }
                            HStack {
                                if let first = actions.first {
                                    Button(first.commandTitle) { workspace.perform(first, item: id) }.buttonStyle(
                                        .borderedProminent
                                    ).focused($editing)
                                }
                                more(Array(actions.dropFirst()), id)
                            }
                        }.controlSize(.small).disabled(!workspace.canAct).padding(.top, 4)
                    }
                }.frame(maxWidth: .infinity, alignment: .leading)
            }
            if let categories = workspace.visibleRows.first(where: { $0.id == workspace.selectedItem })?.shelf?
                .categories, !categories.isEmpty
            {
                ViewThatFits {
                    HStack {
                        ForEach(categories) { tag in
                            Button(tag.title) { workspace.setFilter("category", value: tag.id) }.buttonStyle(.link)
                        }
                    }
                    Menu("Categories") {
                        ForEach(categories) { tag in
                            Button(tag.title) { workspace.setFilter("category", value: tag.id) }
                        }
                    }
                }
            }
            WorkspaceRecords(workspace: workspace, sections: detail.sections ?? [])
            if !detail.text.isEmpty {
                Text(detail.text).font(.callout).foregroundStyle(.secondary).textSelection(.enabled)
            }
        }.frame(maxWidth: .infinity, alignment: .leading).padding(16).onChange(of: workspace.focusListRequest) {
            editing = true
        }
    }
    @ViewBuilder private func more(_ actions: [Action], _ id: String) -> some View {
        if !actions.isEmpty {
            Menu {
                ForEach(actions) { action in Button(action.commandTitle) { workspace.perform(action, item: id) } }
            } label: {
                Image(systemName: "ellipsis")
            }.menuIndicator(.hidden).accessibilityLabel("More actions").fixedSize()
        }
    }
}

struct WorkspaceRecords: View {
    let workspace: WorkspaceSession
    let sections: [DetailSection]
    var showsEmptySections = false
    var body: some View {
        ForEach(sections, id: \.title) { section in
            if showsEmptySections || !section.records.isEmpty {
                Divider()
                VStack(alignment: .leading, spacing: 6) {
                    Text(section.title).font(.subheadline.weight(.semibold)).foregroundStyle(.secondary)
                        .accessibilityAddTraits(.isHeader)
                    Grid(alignment: .leading, horizontalSpacing: 9, verticalSpacing: 6) {
                        ForEach(section.records.filter { $0.attribution != nil }) { record in
                            GridRow(alignment: .firstTextBaseline) {
                                Text(record.title).foregroundStyle(.secondary)
                                Text(record.text).frame(maxWidth: .infinity, alignment: .leading).lineLimit(3)
                                    .textSelection(.enabled)
                                Text(record.attribution ?? "").foregroundStyle(
                                    record.attribution == "Personal" ? AnyShapeStyle(.tint) : AnyShapeStyle(.secondary)
                                ).font(.caption)
                            }.font(.callout)
                        }
                    }
                    ForEach(section.records.filter { $0.attribution == nil }) { record in
                        HStack(spacing: 8) {
                            if let connected = record.connected {
                                Circle().fill(connected ? Color.green : Color.secondary).frame(width: 7, height: 7)
                                    .accessibilityLabel(connected ? "Connected" : "Not connected")
                            } else if let icon = record.icon {
                                Image(systemName: icon).foregroundStyle(.secondary)
                            }
                            VStack(alignment: .leading, spacing: 3) {
                                Text(record.title).font(.callout.weight(.semibold)).lineLimit(1).truncationMode(.middle)
                                    .help(record.title)
                                if !record.text.isEmpty {
                                    ForEach(Array(record.text.components(separatedBy: "\n").enumerated()), id: \.offset)
                                    { _, line in
                                        Text(line).font(.caption).foregroundStyle(.secondary).lineLimit(1)
                                            .truncationMode(.middle).help(line).textSelection(.enabled)
                                    }
                                }
                            }
                            Spacer(minLength: 0)
                            if let actions = record.actions, let first = actions.first {
                                Button(first.commandTitle) { workspace.perform(first, item: record.id) }.fixedSize()
                                if actions.count > 1 {
                                    Menu {
                                        ForEach(actions.dropFirst()) { action in
                                            Button(action.commandTitle) { workspace.perform(action, item: record.id) }
                                        }
                                    } label: {
                                        Image(systemName: "ellipsis")
                                    }.menuIndicator(.hidden).fixedSize().accessibilityLabel("More actions")
                                }
                            }
                        }.disabled(!workspace.canAct).padding(9).background(
                            .quaternary.opacity(0.55), in: RoundedRectangle(cornerRadius: 7)
                        )
                        .controlSize(.small)
                    }
                }
            }
        }
    }
}

private struct ReadingBlock: View {
    let block: Block
    private var attributed: AttributedString {
        var value = AttributedString(block.kind == "bullet" ? "•  " : "")
        for run in block.runs {
            var part = AttributedString(run.text)
            if let link = run.link, let url = URL(string: link) { part.link = url }
            value.append(part)
        }
        return value
    }
    var body: some View {
        Group {
            if block.kind == "image" {
                WorkspaceArtwork(address: block.image, fill: false) {
                    Label(block.runs.map(\.text).joined(), systemImage: "photo").foregroundStyle(.secondary)
                }.frame(minHeight: 80, maxHeight: 300)
            } else {
                Text(attributed).font(
                    block.kind == "code"
                        ? .system(size: 14, design: .monospaced)
                        : .system(
                            size: block.kind == "heading" ? 18 : 15,
                            weight: block.kind == "heading" ? .semibold : .regular)
                )
                .lineSpacing(5).textSelection(.enabled)
                .foregroundStyle(block.kind == "quote" ? .secondary : .primary)
                .padding(block.kind == "quote" ? 12 : 0)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background {
                    if block.kind == "quote" { RoundedRectangle(cornerRadius: 6).fill(.quaternary.opacity(0.5)) }
                }
                .overlay(alignment: .leading) { if block.kind == "quote" { Capsule().fill(.tint).frame(width: 3) } }
            }
        }
    }
}
