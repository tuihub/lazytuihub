import SwiftUI

struct DocumentSectionView: View {
    let section: ComponentSection
    let workspace: WorkspaceSession
    @State private var requestedWidth: CGFloat?

    init(section: ComponentSection, workspace: WorkspaceSession) {
        self.section = section
        self.workspace = workspace
        _requestedWidth = State(initialValue: section.startWidth.map { CGFloat($0) })
    }
    @State private var available: CGFloat = 0

    private var width: CGFloat { max(1, min(available, requestedWidth ?? available)) }
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            if !section.title.isEmpty {
                Text(section.title).font(.title3.weight(.semibold)).accessibilityAddTraits(.isHeader)
            }
            if let description = section.description {
                Text(description).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            }
            VStack(alignment: .leading, spacing: 0) {
                if section.controls != nil || section.resizable {
                    VStack(alignment: .leading, spacing: 8) {
                        if let controls = section.controls {
                            ComponentGroup(title: "", children: controls, arrangement: "Row", workspace: workspace)
                        }
                        if section.resizable {
                            WrappingLayout(horizontalSpacing: 8, verticalSpacing: 4) {
                                Text("Width").foregroundStyle(.secondary)
                                Slider(
                                    value: Binding(get: { width }, set: { requestedWidth = $0 }),
                                    in: min(96, max(2, available) / 2)...max(2, available)
                                ).accessibilityLabel("Preview width").frame(width: 106)
                                ForEach(section.widths ?? [160, 320], id: \.self) { preset in
                                    Button("\(preset) pt") { requestedWidth = CGFloat(preset) }.disabled(
                                        CGFloat(preset) > available)
                                }
                                Button("Fit") { requestedWidth = nil }
                            }
                        }
                    }.controlSize(.small).padding(10)
                    Divider()
                }
                DocumentCanvas(
                    requestedWidth: section.resizable ? requestedWidth : nil
                ) {
                    if section.resizable {
                        PreviewViewport(width: width) { contents }
                    } else {
                        contents
                    }
                }
                .environment(\.showsGroupSpacing, section.showsSpacing ?? false)
                .background { if section.resizable { UnusedCanvas() } }
                .onGeometryChange(for: CGFloat.self) {
                    $0.size.width
                } action: {
                    available = $0
                }
                .padding(14)
                if let usage = section.usage {
                    Divider()
                    CodeView(source: usage.source, title: usage.title).padding(10)
                }
            }.background(.background.secondary, in: RoundedRectangle(cornerRadius: 8))
                .overlay { RoundedRectangle(cornerRadius: 8).strokeBorder(.separator).allowsHitTesting(false) }
        }
    }
    @ViewBuilder private var contents: some View {
        if section.previewPanel == true {
            ForEach(Array(section.content.enumerated()), id: \.offset) { _, component in
                switch component {
                case .button(let action, _, _):
                    WorkspaceForm(
                        form: FormRequest(id: 0, action: action, item: "", candidates: nil, searching: false),
                        workspace: workspace, preview: true
                    )
                    .background(.background, in: RoundedRectangle(cornerRadius: 8))
                    .allowsHitTesting(false).accessibilityHidden(true).padding(.bottom, 10)
                case .container(_, let children, "popover"):
                    GroupBox {
                        ComponentGroup(title: "", children: children, arrangement: "Stack", workspace: workspace)
                    }.padding(.bottom, 10)
                default: EmptyView()
                }
            }
        }
        ComponentGroup(
            title: "", children: section.content, arrangement: section.horizontal ? "Row" : "Stack",
            workspace: workspace
        )
        .frame(minWidth: 0, maxWidth: .infinity, alignment: .leading)
    }

}
