import SwiftUI

struct ComponentProgress: View {
    let title: String
    let fraction: Double?
    var body: some View {
        if let fraction {
            ProgressView(title, value: fraction).frame(maxWidth: 240)
        } else {
            HStack {
                ProgressView().controlSize(.small)
                Text(title)
            }
        }
    }
}
