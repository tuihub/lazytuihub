import SwiftUI

struct ComponentGroup: View {
    let title: String
    let children: [Component]
    let arrangement: String
    let workspace: WorkspaceSession

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            if !title.isEmpty {
                Text(title).font(.caption.weight(.semibold)).foregroundStyle(.secondary)
            }
            arrangementView
            if showsGaps && children.count > 1 && arrangement != "Grid" {
                Label(
                    "\(Int(arrangement == "Row" ? AdaptiveRow().gap : stackSpacing)) pt between items",
                    systemImage: "ruler"
                )
                .font(.caption.monospacedDigit()).foregroundStyle(.secondary)
            }
        }
    }

    @Environment(\.showsGroupSpacing) private var showsGaps
    private let stackSpacing: CGFloat = 6

    @ViewBuilder private var arrangementView: some View {
        Group {
            switch arrangement {
            case "Row":
                if children.count == 1 { items } else { AdaptiveRow { items } }
            case "Wrap":
                WrappingLayout { items }
            case "Grid":
                LazyVGrid(
                    columns: [GridItem(.adaptive(minimum: 128), alignment: .topLeading)], alignment: .leading,
                    spacing: 12
                ) { items }
            default:
                VStack(alignment: .leading, spacing: stackSpacing) { items }
            }
        }.background { if showsGaps && children.count > 1 { Color.accentColor.opacity(0.25) } }
    }

    private var items: some View {
        ForEach(Array(children.enumerated()), id: \.offset) { _, child in
            ComponentView(component: child, workspace: workspace)
        }
    }
}

extension EnvironmentValues { @Entry var showsGroupSpacing = false }
