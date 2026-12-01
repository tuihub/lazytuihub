import SwiftUI

struct RecordSectionList: View {
    let workspace: WorkspaceSession
    let sections: [DetailSection]
    var categories: [Choice] = []
    var showsEmptySections = false
    var prominentDisconnectedActions = false
    var cardControlSize: ControlSize = .small

    private var visibleSections: [DetailSection] {
        sections.filter { showsEmptySections || !$0.records.isEmpty }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 18) {
            ForEach(visibleSections, id: \.title) { section in
                VStack(alignment: .leading, spacing: 8) {
                    Text(section.title)
                        .font(.system(size: 12.5, weight: .semibold))
                        .foregroundStyle(.secondary)
                        .accessibilityAddTraits(.isHeader)

                    let attributed = section.records.filter { $0.attribution != nil }
                    let unattributed = section.records.filter { $0.attribution == nil }

                    if !attributed.isEmpty {
                        metadataGrid(attributed, includeCategories: section.title == "Metadata" && !categories.isEmpty)
                    } else if section.title == "Metadata" && !categories.isEmpty {
                        metadataGrid([], includeCategories: true)
                    }

                    if !unattributed.isEmpty {
                        VStack(alignment: .leading, spacing: 8) {
                            ForEach(unattributed) { record in
                                RecordCard(
                                    record: record, workspace: workspace,
                                    prominentDisconnectedAction: prominentDisconnectedActions,
                                    controlSize: cardControlSize)
                            }
                        }
                    }
                }
            }
            if !categories.isEmpty && !visibleSections.contains(where: { $0.title == "Metadata" }) {
                VStack(alignment: .leading, spacing: 8) {
                    Text("Categories")
                        .font(.system(size: 12.5, weight: .semibold))
                        .foregroundStyle(.secondary)
                        .accessibilityAddTraits(.isHeader)
                    categoryPills
                }
            }
        }
    }

    private func metadataGrid(_ records: [Record], includeCategories: Bool) -> some View {
        DescriptionList(records: records) {
            if includeCategories {
                GridRow(alignment: .firstTextBaseline) {
                    Text("Categories")
                        .font(.system(size: 12))
                        .foregroundStyle(.secondary)
                    categoryPills
                        .frame(maxWidth: .infinity, alignment: .leading)
                    Text("Personal")
                        .font(.system(size: 11.5))
                        .foregroundStyle(.secondary)
                }
            }
        }
    }

    private var categoryPills: some View {
        WrappingLayout {
            ForEach(categories) { tag in
                Button(tag.title) {
                    workspace.setFilter("category", value: tag.id)
                }
                .buttonStyle(.plain)
                .font(.system(size: 11.5, weight: .medium))
                .foregroundStyle(.tint)
                .padding(.horizontal, 8)
                .padding(.vertical, 3)
                .background(.tint.opacity(0.12), in: Capsule())
            }
        }
    }
}
