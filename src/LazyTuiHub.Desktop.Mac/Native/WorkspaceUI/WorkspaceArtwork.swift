import SwiftUI

struct WorkspaceArtwork<Placeholder: View>: View {
    let address: String?
    let fill: Bool
    @ViewBuilder let placeholder: () -> Placeholder
    @State private var artwork: NSImage?
    private static var client: URLSession { ArtworkClient.session }
    var body: some View {
        Group {
            if let artwork {
                Image(nsImage: artwork).resizable().aspectRatio(contentMode: fill ? .fill : .fit)
            } else {
                placeholder()
            }
        }.task(id: address) {
            artwork = nil
            guard let address, let url = URL(string: address), ["https", "http"].contains(url.scheme ?? "") else {
                return
            }
            var request = URLRequest(url: url)
            request.setValue(WorkspaceSession.current?.httpIdentity, forHTTPHeaderField: "User-Agent")
            do {
                let (data, response) = try await Self.client.data(for: request)
                guard !Task.isCancelled, let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode)
                else { return }
                artwork = NSImage(data: data)
            } catch { return }
        }
    }
}

private enum ArtworkClient {
    static let session = URLSession(configuration: .ephemeral)
}
