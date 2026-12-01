import SwiftUI

struct TabPages: View {
    struct Data: Decodable {
        struct Page: Decodable, Identifiable {
            let id, title: String
            let content: [Component]
        }
        let id, title: String
        let tabs: [Page]
        let selected: String?
        let style: String
    }
    let data: Data
    let workspace: WorkspaceSession

    var body: some View {
        if data.style == "Strip" {
            VStack(alignment: .leading, spacing: 10) {
                WrappingLayout(horizontalSpacing: 16, verticalSpacing: 4) {
                    ForEach(data.tabs) { page in
                        let active = page.id == (data.selected ?? data.tabs.first?.id)
                        Button {
                            workspace.setFilter(data.id, value: page.id)
                        } label: {
                            Text(page.title).padding(.vertical, 5).overlay(alignment: .bottom) {
                                if active { Rectangle().fill(.tint).frame(height: 2) }
                            }
                        }.buttonStyle(.plain).accessibilityAddTraits(active ? .isSelected : [])
                    }
                }
                if let page = data.tabs.first(where: { $0.id == data.selected }) ?? data.tabs.first {
                    ComponentGroup(title: "", children: page.content, arrangement: "Stack", workspace: workspace)
                }
            }.accessibilityLabel(data.title)
        } else {
            TabView(
                selection: Binding(
                    get: { data.selected ?? data.tabs.first?.id ?? "" },
                    set: { workspace.setFilter(data.id, value: $0) })
            ) {
                ForEach(data.tabs) { page in
                    ComponentGroup(title: "", children: page.content, arrangement: "Stack", workspace: workspace)
                        .padding().tabItem { Text(page.title) }.tag(page.id)
                }
            }.accessibilityLabel(data.title)
        }
    }
}
