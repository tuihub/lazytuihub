import SwiftUI

extension Detail {
    var webURL: URL? {
        guard let link, let url = URL(string: link), ["https", "http"].contains(url.scheme ?? "") else { return nil }
        return url
    }
}

struct WorkspaceDetail: View {
    let workspace: WorkspaceSession
    var readingHorizontalPadding: CGFloat = 32
    var compactDetail = false

    var body: some View {
        if let custom = workspace.customDetail {
            PluginContent(view: custom).id(ObjectIdentifier(custom))
        } else if let detail = workspace.detail {
            ScrollView {
                if workspace.surfaceKind == .reader {
                    ArticleReader(detail: detail, horizontalPadding: readingHorizontalPadding)
                } else if workspace.surfaceKind == .games {
                    InspectorView(workspace: workspace, detail: detail, compact: compactDetail)
                } else {
                    GenericDetail(workspace: workspace, detail: detail)
                }
            }
            .background(workspace.surfaceKind == .reader ? Color(nsColor: .textBackgroundColor) : .clear)
            .id(workspace.selectedItem)
        } else {
            Color.clear
                .background(workspace.surfaceKind == .reader ? Color(nsColor: .textBackgroundColor) : .clear)
                .accessibilityHidden(true)
        }
    }
}

private struct GenericDetail: View {
    let workspace: WorkspaceSession
    let detail: Detail

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text(detail.title)
                .font(.title3.bold())
                .accessibilityAddTraits(.isHeader)
            if let result = workspace.resultText {
                ScrollView(.horizontal, showsIndicators: false) {
                    Text(result)
                        .font(.system(size: 12.5, design: .monospaced))
                        .textSelection(.enabled)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                .padding(12)
                .background(.quaternary.opacity(0.45), in: RoundedRectangle(cornerRadius: 8, style: .continuous))
                .overlay {
                    RoundedRectangle(cornerRadius: 8, style: .continuous)
                        .strokeBorder(.primary.opacity(0.08), lineWidth: 0.5)
                }
            } else if !detail.text.isEmpty {
                Text(detail.text)
                    .font(.callout)
                    .foregroundStyle(.secondary)
                    .textSelection(.enabled)
            }
            if let actions = detail.actions, !actions.isEmpty {
                HStack(spacing: 8) {
                    ForEach(actions) { action in
                        Button(action.commandTitle) {
                            if let id = workspace.selectedItem { workspace.perform(action, item: id) }
                        }
                        .buttonStyle(.borderedProminent)
                        .disabled(!workspace.canAct)
                    }
                }
            }
            if let sections = detail.sections, !sections.isEmpty {
                RecordSectionList(workspace: workspace, sections: sections)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(20)
    }
}
