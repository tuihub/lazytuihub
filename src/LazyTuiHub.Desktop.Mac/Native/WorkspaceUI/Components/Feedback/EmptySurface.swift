import SwiftUI

struct EmptySurface<Actions: View>: View {
    let title, description, symbol: String
    @ViewBuilder let actions: () -> Actions
    var body: some View {
        VStack(spacing: 12) {
            Image(systemName: symbol)
                .font(.system(size: 36, weight: .light))
                .foregroundStyle(.tertiary)
                .padding(.bottom, 2)
            Text(title)
                .font(.system(size: 18, weight: .semibold))
            if !description.isEmpty {
                Text(description)
                    .font(.system(size: 13))
                    .lineSpacing(3)
                    .foregroundStyle(.secondary)
            }
            actions()
        }.multilineTextAlignment(.center)
    }
}
