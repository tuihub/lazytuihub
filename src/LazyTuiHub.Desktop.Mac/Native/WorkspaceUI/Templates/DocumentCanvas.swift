import SwiftUI

struct DocumentCanvas: Layout {
    let requestedWidth: CGFloat?

    private func column(_ available: CGFloat) -> CGFloat {
        min(available, requestedWidth ?? available)
    }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        guard let content = subviews.first else { return .zero }
        let width = proposal.width ?? content.sizeThatFits(.unspecified).width
        let size = content.sizeThatFits(ProposedViewSize(width: column(width), height: nil))
        return CGSize(width: width, height: size.height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        subviews.first?.place(
            at: bounds.origin, anchor: .topLeading,
            proposal: ProposedViewSize(width: column(bounds.width), height: bounds.height))
    }
}
