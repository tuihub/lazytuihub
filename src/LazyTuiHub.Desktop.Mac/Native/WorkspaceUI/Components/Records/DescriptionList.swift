import SwiftUI

struct DescriptionList<ExtraRows: View>: View {
    let records: [Record]
    @ViewBuilder let extraRows: ExtraRows
    var body: some View {
        Grid(alignment: .leading, horizontalSpacing: 12, verticalSpacing: 8) {
            ForEach(records) { record in
                GridRow(alignment: .firstTextBaseline) {
                    Text(record.title)
                        .font(.system(size: 12))
                        .foregroundStyle(.secondary)
                    Text(record.text)
                        .font(.system(size: 12.5, weight: .medium))
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .lineLimit(3)
                        .textSelection(.enabled)
                    attributionLabel(record.attribution ?? "")
                }
            }
            extraRows
        }
    }
    @ViewBuilder
    private func attributionLabel(_ source: String) -> some View {
        if source == "Personal" {
            HStack(spacing: 3) {
                Text(source)
                Image(systemName: "arrow.counterclockwise")
                    .font(.system(size: 9.5, weight: .semibold))
            }
            .font(.system(size: 11.5, weight: .medium))
            .foregroundStyle(.tint)
        } else {
            Text(source)
                .font(.system(size: 11.5))
                .foregroundStyle(.secondary)
        }
    }

}
