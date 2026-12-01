import SwiftUI

struct WrappingLayout: Layout {
    var horizontalSpacing: CGFloat = 6
    var verticalSpacing: CGFloat = 6

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        layout(subviews, width: proposal.width ?? .infinity, origin: .zero, place: false)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        _ = layout(subviews, width: bounds.width, origin: bounds.origin, place: true)
    }

    private func layout(_ views: Subviews, width: CGFloat, origin: CGPoint, place: Bool) -> CGSize {
        var x: CGFloat = 0
        var y: CGFloat = 0
        var line: CGFloat = 0
        var maxWidth: CGFloat = 0
        for view in views {
            let size = view.sizeThatFits(.unspecified)
            if x > 0 && x + size.width > width {
                x = 0
                y += line + verticalSpacing
                line = 0
            }
            if place {
                view.place(
                    at: CGPoint(x: origin.x + x, y: origin.y + y),
                    anchor: .topLeading,
                    proposal: .unspecified
                )
            }
            line = max(line, size.height)
            maxWidth = max(maxWidth, x + size.width)
            x += size.width + horizontalSpacing
        }
        return CGSize(width: maxWidth, height: y + line)
    }
}
