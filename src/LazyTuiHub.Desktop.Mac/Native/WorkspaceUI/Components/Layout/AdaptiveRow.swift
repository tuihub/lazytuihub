import SwiftUI

/// Keeps each control mounted while its container changes direction.
struct AdaptiveRow: Layout {
    let gap: CGFloat = 16

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let sizes = subviews.map { $0.sizeThatFits(.unspecified) }
        let required = sizes.map(\.width).reduce(0, +) + spacing(sizes.count)
        let width = proposal.width ?? required
        if required <= width {
            return CGSize(width: required, height: sizes.map(\.height).max() ?? 0)
        }
        let heights = subviews.map { $0.sizeThatFits(ProposedViewSize(width: width, height: nil)).height }
        return CGSize(width: width, height: heights.reduce(0, +) + spacing(heights.count))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let sizes = subviews.map { $0.sizeThatFits(.unspecified) }
        let required = sizes.map(\.width).reduce(0, +) + spacing(sizes.count)
        let horizontal = required <= bounds.width + 0.5
        var offset: CGFloat = 0
        for (index, view) in subviews.enumerated() {
            let size = sizes[index]
            let slotWidth = size.width
            let offer =
                horizontal
                ? ProposedViewSize(width: slotWidth, height: size.height)
                : ProposedViewSize(width: bounds.width, height: nil)
            let point =
                horizontal
                ? CGPoint(x: bounds.minX + offset, y: bounds.midY) : CGPoint(x: bounds.minX, y: bounds.minY + offset)
            view.place(at: point, anchor: horizontal ? .leading : .topLeading, proposal: offer)
            offset += (horizontal ? slotWidth : view.sizeThatFits(offer).height) + gap
        }
    }

    private func spacing(_ count: Int) -> CGFloat { CGFloat(max(0, count - 1)) * gap }
}
