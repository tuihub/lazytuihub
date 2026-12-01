import SwiftUI

struct ArticleReader: View {
    let detail: Detail
    let horizontalPadding: CGFloat

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let byline = detail.byline {
                HStack(spacing: 5) {
                    if byline.unread { Circle().fill(.tint).frame(width: 7, height: 7).accessibilityLabel("Unread") }
                    Text(byline.source)
                    if let time = TimestampFormatting.parse(byline.published) {
                        Text("·")
                        Text(TimestampFormatting.detailLabel(for: time))
                    }
                }
                .font(.system(size: 12.5, weight: .medium))
                .foregroundStyle(.secondary)
                .padding(.bottom, 8)
            }

            Text(detail.title)
                .font(.system(size: 22, weight: .bold))
                .lineSpacing(5)
                .accessibilityAddTraits(.isHeader)
                .padding(.bottom, 18)

            Divider()
                .padding(.bottom, 20)

            VStack(alignment: .leading, spacing: 16) {
                ForEach(Array((detail.blocks ?? []).enumerated()), id: \.offset) { _, block in
                    ReadingBlock(block: block)
                }
            }

            if let url = detail.webURL {
                Divider()
                    .padding(.top, 24)
                    .padding(.bottom, 14)
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    Text("Original:")
                        .font(.system(size: 12.5))
                        .foregroundStyle(.secondary)
                    ExternalResourceLink(title: url.absoluteString, destination: url)
                        .font(.system(size: 12.5))
                        .help(url.absoluteString)
                }
            }
        }
        .textSelection(.enabled)
        .frame(maxWidth: 560, alignment: .leading)
        .padding(.horizontal, horizontalPadding)
        .padding(.vertical, 28)
        .frame(maxWidth: .infinity)
    }
}

private struct ReadingBlock: View {
    let block: Block

    private var attributed: AttributedString {
        var value = AttributedString()
        for run in block.runs {
            var part = AttributedString(run.text)
            if let link = run.link, let url = URL(string: link) { part.link = url }
            value.append(part)
        }
        return value
    }

    var body: some View {
        switch block.kind {
        case "image":
            WorkspaceArtwork(address: block.image, fill: false) {
                HStack(spacing: 8) {
                    Image(systemName: "photo")
                        .font(.title3)
                    Text(block.runs.map(\.text).joined())
                        .font(.callout)
                }
                .foregroundStyle(.secondary)
                .frame(maxWidth: .infinity, minHeight: 110)
                .background(.quaternary.opacity(0.35), in: RoundedRectangle(cornerRadius: 8, style: .continuous))
            }
            .frame(maxWidth: .infinity, minHeight: 96, maxHeight: 340)
            .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
        case "quote":
            Text(attributed)
                .font(.system(size: 15))
                .lineSpacing(6)
                .foregroundStyle(.primary.opacity(0.84))
                .padding(.leading, 16)
                .padding(.trailing, 14)
                .padding(.vertical, 12)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(.quaternary.opacity(0.45))
                .overlay(alignment: .leading) {
                    Rectangle()
                        .fill(.tint)
                        .frame(width: 3)
                }
                .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
        case "code":
            ScrollView(.horizontal, showsIndicators: false) {
                Text(attributed)
                    .font(.system(size: 13, design: .monospaced))
                    .lineSpacing(4)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
            .padding(12)
            .background(.quaternary.opacity(0.45), in: RoundedRectangle(cornerRadius: 8, style: .continuous))
            .overlay {
                RoundedRectangle(cornerRadius: 8, style: .continuous)
                    .strokeBorder(.primary.opacity(0.08), lineWidth: 0.5)
            }
        case "bullet":
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Text("•")
                    .font(.system(size: 15, weight: .medium))
                    .foregroundStyle(.secondary)
                Text(attributed)
                    .font(.system(size: 15))
                    .lineSpacing(6)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
        case "heading":
            Text(attributed)
                .font(.system(size: 18, weight: .semibold))
                .lineSpacing(4)
                .padding(.top, 8)
                .frame(maxWidth: .infinity, alignment: .leading)
        default:
            Text(attributed)
                .font(.system(size: 15))
                .lineSpacing(7)
                .frame(maxWidth: .infinity, alignment: .leading)
        }
    }
}
