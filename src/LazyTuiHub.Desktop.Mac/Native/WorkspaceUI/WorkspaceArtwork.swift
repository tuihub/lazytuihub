import SwiftUI

struct WorkspaceArtwork<Placeholder: View>: View {
    let address: String?
    let fill: Bool
    @ViewBuilder let placeholder: () -> Placeholder
    @State private var artwork: NSImage?

    init(address: String?, fill: Bool, @ViewBuilder placeholder: @escaping () -> Placeholder) {
        self.address = address
        self.fill = fill
        self.placeholder = placeholder
        _artwork = State(initialValue: address.flatMap { ArtworkCache.shared.image(for: $0) })
    }

    var body: some View {
        Group {
            if let artwork {
                Image(nsImage: artwork)
                    .resizable()
                    .aspectRatio(contentMode: fill ? .fill : .fit)
            } else {
                placeholder()
            }
        }
        .task(id: address) {
            guard let address else {
                artwork = nil
                return
            }
            if let cached = ArtworkCache.shared.image(for: address) {
                artwork = cached
                return
            }
            artwork = nil
            let prefix = "data:image/svg+xml;base64,"
            if address.hasPrefix(prefix), let data = Data(base64Encoded: String(address.dropFirst(prefix.count))) {
                artwork = NSImage(data: data)
                return
            }
            guard let url = URL(string: address), ["https", "http"].contains(url.scheme ?? "") else { return }
            var request = URLRequest(url: url)
            request.setValue(WorkspaceSession.current?.httpIdentity, forHTTPHeaderField: "User-Agent")
            do {
                let (data, response) = try await ArtworkCache.session.data(for: request)
                guard !Task.isCancelled,
                    let http = response as? HTTPURLResponse,
                    (200..<300).contains(http.statusCode),
                    let image = NSImage(data: data)
                else { return }
                ArtworkCache.shared.store(image, for: address)
                artwork = image
            } catch {
                return
            }
        }
    }
}

@MainActor
private final class ArtworkCache {
    static let shared = ArtworkCache()
    static let session = URLSession(configuration: .ephemeral)
    private let cache: NSCache<NSString, NSImage> = {
        let store = NSCache<NSString, NSImage>()
        store.countLimit = 200
        return store
    }()

    func image(for address: String) -> NSImage? {
        cache.object(forKey: address as NSString)
    }

    func store(_ image: NSImage, for address: String) {
        cache.setObject(image, forKey: address as NSString)
    }
}
