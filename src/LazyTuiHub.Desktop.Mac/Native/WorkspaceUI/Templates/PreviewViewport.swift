import SwiftUI

struct PreviewViewport<Content: View>: View {
    let width: CGFloat
    @ViewBuilder let content: Content

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 4) {
                Rectangle().frame(width: 1, height: 8)
                Rectangle().frame(height: 1)
                Text("\(Int(width.rounded())) pt").font(.caption.monospacedDigit()).fixedSize()
                Rectangle().frame(height: 1)
                Rectangle().frame(width: 1, height: 8)
            }.foregroundStyle(.secondary).padding(.bottom, 5)
            content
                .padding(8)
                .frame(minWidth: 0, maxWidth: .infinity, minHeight: 48, alignment: .leading)
                .background(.background)
                .overlay { Rectangle().strokeBorder(.secondary.opacity(0.6)) }
                .overlay(alignment: .trailing) { Rectangle().fill(.tint).frame(width: 2) }
        }.background(.background)
    }
}

struct UnusedCanvas: View {
    var body: some View {
        Canvas { context, size in
            var stripes = Path()
            for x in stride(from: -size.height, to: size.width, by: 9) {
                stripes.move(to: CGPoint(x: x, y: size.height))
                stripes.addLine(to: CGPoint(x: x + size.height, y: 0))
            }
            context.stroke(stripes, with: .color(.secondary.opacity(0.18)), lineWidth: 1)
        }.accessibilityHidden(true).allowsHitTesting(false)
    }
}
