import SwiftUI

struct Cover: View {
    let row: Item
    var compact = false

    private var cornerRadius: CGFloat { compact ? 7 : 10 }

    var body: some View {
        Rectangle()
            .fill(Color(nsColor: .controlBackgroundColor).opacity(0.6))
            .aspectRatio(2 / 3, contentMode: .fit)
            .overlay {
                WorkspaceArtwork(address: row.shelf?.artwork, fill: true) {
                    placeholder
                }
            }
            .clipShape(RoundedRectangle(cornerRadius: cornerRadius, style: .continuous))
            .overlay {
                RoundedRectangle(cornerRadius: cornerRadius, style: .continuous)
                    .strokeBorder(.primary.opacity(0.11), lineWidth: 0.75)
            }
    }

    @ViewBuilder
    private var placeholder: some View {
        if compact {
            VStack(spacing: 4) {
                Image(systemName: "gamecontroller")
                    .font(.title3.weight(.light))
                    .foregroundStyle(.tertiary)
                Text(row.title)
                    .font(.system(size: 9.5, weight: .medium))
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .lineLimit(3)
            }
            .padding(6)
        } else {
            VStack(spacing: 6) {
                Spacer(minLength: 10)
                Image(systemName: "gamecontroller")
                    .font(.system(size: 26, weight: .light))
                    .foregroundStyle(.tertiary)
                Text("No Cover")
                    .font(.system(size: 10.5))
                    .foregroundStyle(.tertiary)
                Text(row.title)
                    .font(.system(size: 13, weight: .medium))
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .lineLimit(3)
                    .padding(.top, 2)
                Spacer(minLength: 8)
                if let evidence = row.shelf?.detection {
                    Text(evidence)
                        .font(.system(size: 11, weight: .medium))
                        .foregroundStyle(.orange)
                        .lineLimit(1)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 4)
                        .background(.orange.opacity(0.14), in: Capsule())
                        .overlay {
                            Capsule().strokeBorder(.orange.opacity(0.28), lineWidth: 0.5)
                        }
                        .padding(.bottom, 6)
                } else if !row.sources.isEmpty {
                    Text(row.sources)
                        .font(.caption2)
                        .foregroundStyle(.tertiary)
                        .lineLimit(1)
                        .padding(.bottom, 6)
                }
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 10)
        }
    }
}

struct GameCard: View {
    let row: Item
    let selected: Bool
    let query: String

    private var matchedAlias: String? {
        guard !query.isEmpty, !row.title.localizedCaseInsensitiveContains(query) else { return nil }
        return row.shelf?.aliases?.first { $0.localizedCaseInsensitiveContains(query) }
    }

    private var captionText: String {
        if let alias = matchedAlias {
            return ["Alias: " + alias, row.minutes >= 0 ? row.duration : nil]
                .compactMap { $0 }
                .joined(separator: " · ")
        }
        return [
            row.subtitle,
            row.minutes >= 0 ? row.duration : nil,
            row.shelf?.needsMatch == true ? "Needs match" : nil,
        ]
        .compactMap { $0 }
        .joined(separator: " · ")
    }

    private var captionStyle: AnyShapeStyle {
        if matchedAlias != nil { return AnyShapeStyle(.tint) }
        if row.shelf?.needsMatch == true { return AnyShapeStyle(.orange) }
        return AnyShapeStyle(.secondary)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 5) {
            Cover(row: row)
                .accessibilityHidden(true)
                .padding(3)
                .overlay {
                    if selected {
                        RoundedRectangle(cornerRadius: 12.5, style: .continuous)
                            .strokeBorder(Color.accentColor, lineWidth: 2.5)
                    }
                }
            VStack(alignment: .leading, spacing: 3) {
                Text(row.title)
                    .font(.system(size: 13, weight: .semibold))
                    .lineSpacing(1.5)
                    .lineLimit(2)
                Text(captionText)
                    .font(.system(size: 11.5))
                    .monospacedDigit()
                    .lineLimit(1)
                    .foregroundStyle(captionStyle)
            }
            .padding(.horizontal, 3)
            .frame(height: 52, alignment: .topLeading)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }
}
