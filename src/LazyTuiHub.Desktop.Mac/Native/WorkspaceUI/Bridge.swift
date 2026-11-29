import SwiftUI

public typealias Receiver = @convention(c) (UnsafePointer<CChar>) -> Void

public typealias Mount =
    @convention(c) (UnsafePointer<CChar>, UnsafePointer<CChar>, UnsafePointer<CChar>) -> UnsafeMutableRawPointer?

struct Choice: Identifiable, Codable, Equatable {
    let id, title: String
    var icon: String? = nil
}
struct Field: Identifiable, Decodable {
    let id, title: String
    let secret: Bool
    let value: String?
}
struct Action: Identifiable, Decodable {
    let id, title: String
    let fields: [Field]?
    let icon, dataLossNotice: String?
    var opensSheet: Bool { !(fields ?? []).isEmpty || dataLossNotice != nil }
    var commandTitle: String { title + (opensSheet ? "…" : "") }
}
struct Filter: Identifiable, Decodable, Equatable {
    let id, title: String
    let choices: [Choice]
}
struct Item: Identifiable, Decodable, Equatable {
    let id, title, subtitle: String
    var progress: Double? = nil
    var icon: String? = nil
}
struct CollectionPage: Decodable {
    let items: [Item], empty: String
    let selectionActions: [Choice]?
    let actions: [Action]?, filters: [Filter]?, next: String?, customView: String?
}
struct Detail: Decodable {
    let title, text: String
    let actions: [Action]?
    let customView: String?
}
private struct Intent: Encodable {
    let kind, key, value: String
    let append: Bool
    let selected: [String]
    let fields: [String: String]
}

@MainActor
final class Bridge {
    private let receive: Receiver
    private let mount: Mount
    init(_ receive: @escaping Receiver, _ mount: @escaping Mount) {
        self.receive = receive
        self.mount = mount
    }

    func send(
        _ kind: String, key: String = "", value: String = "", append: Bool = false,
        selected: [String] = [], fields: [String: String] = [:]
    ) {
        let intent = Intent(kind: kind, key: key, value: value, append: append, selected: selected, fields: fields)
        do {
            let data = try JSONEncoder().encode(intent)
            String(decoding: data, as: UTF8.self).withCString(receive)
        } catch { NSApp.presentError(error) }
    }

    func custom(page: String, slot: String, item: String) -> NSView? {
        guard let pointer = mount(page, slot, item) else { return nil }
        return Unmanaged<NSView>.fromOpaque(pointer).takeRetainedValue()
    }
}

@MainActor @c(workspace_update)
public func workspaceUpdate(_ text: UnsafePointer<CChar>?) {
    guard let text else {
        NSApp.terminate(nil)
        return
    }
    do {
        let state = try JSONDecoder().decode(WorkspaceState.self, from: Data(bytes: text, count: strlen(text)))
        WorkspaceSession.current?.present(state)
    } catch { NSApp.presentError(error) }
}

public typealias Shutdown = @convention(c) () -> Void

@MainActor @c(workspace_run)
public func workspaceRun(_ receive: @escaping Receiver, _ mount: @escaping Mount, _ shutdown: @escaping Shutdown) {
    precondition(Thread.isMainThread)
    let bridge = Bridge(receive, mount)
    WorkspaceSession.current = WorkspaceSession(bridge: bridge)
    let token = NotificationCenter.default.addObserver(
        forName: NSApplication.willTerminateNotification,
        object: nil, queue: .main
    ) { _ in shutdown() }
    NSApplication.shared.setActivationPolicy(.regular)
    WorkspaceApp.main()
    NotificationCenter.default.removeObserver(token)
    WorkspaceSession.current = nil
}
