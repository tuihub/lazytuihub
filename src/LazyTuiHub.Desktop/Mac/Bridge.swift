import SwiftUI

public typealias Receiver = @convention(c) (Int32, UnsafePointer<CChar>?) -> Void

public typealias Mount = @convention(c) (UnsafePointer<CChar>, UnsafePointer<CChar>, UnsafePointer<CChar>) -> UnsafeMutableRawPointer?

struct Choice: Identifiable, Codable, Equatable { let id, title: String; var icon: String? = nil }
struct Field: Identifiable, Decodable { let id, title: String; let secret: Bool; let value: String? }
struct Action: Identifiable, Decodable {
    let id, title: String
    let fields: [Field]?
    let icon, dataLossNotice: String?
    var opensSheet: Bool { !(fields ?? []).isEmpty || dataLossNotice != nil }
    var commandTitle: String { title + (opensSheet ? "…" : "") }
}
struct Filter: Identifiable, Decodable, Equatable { let id, title: String; let choices: [Choice] }
struct Item: Identifiable, Decodable, Equatable { let id, title, subtitle: String; var progress: Double? = nil; var icon: String? = nil }
struct CollectionPage: Decodable {
    let items: [Item], empty: String
    let selectionActions: [Choice]?
    let actions: [Action]?, filters: [Filter]?, next: String?, customView: String?
}
struct Detail: Decodable { let title, text: String; let actions: [Action]?; let customView: String? }
struct BatchResult: Decodable { let notice: String; let select: [String]? }
private struct Request: Encodable {
    let selected: [String]
    let kind, page, cursor, item, action: String
    let fields: [String: String]
}
private struct Response<T: Decodable>: Decodable { let result: T?; let error: String? }
struct WorkspaceError: LocalizedError {
    let message: String
    var errorDescription: String? { message }
}

final class Bridge {
    let receive: Receiver
    let mount: Mount
    var stop: (() -> Void)?
    var changed: (() -> Void)?
    private var observers: [Int32: ([Item]) -> Void] = [:]
    private var pending: [Int32: (Data) -> Void] = [:]
    private var sequence: Int32 = 0
    init(_ receive: @escaping Receiver, _ mount: @escaping Mount) { self.receive = receive; self.mount = mount }
    func custom(page: String, slot: String?, item: String = "") -> NSView? {
        guard let slot, let pointer = mount(page, slot, item) else { return nil }
        return Unmanaged<NSView>.fromOpaque(pointer).takeRetainedValue()
    }

    @discardableResult
    func request<T: Decodable>(_ kind: String, page: String = "", item: String = "",
                                action: String = "", fields: [String: String] = [:], cursor: String = "",
                                selected: [String] = [], updates: (([Item]) -> Void)? = nil,
                                completion: @escaping (Result<T, Error>) -> Void) -> Int32 {
        let request = Request(selected: selected, kind: kind, page: page, cursor: cursor, item: item, action: action, fields: fields)
        sequence += 1
        let id = sequence
        observers[id] = updates
        do {
            let data = try JSONEncoder().encode(request)
            pending[id] = { data in
                completion(Result {
                    let reply = try JSONDecoder().decode(Response<T>.self, from: data)
                    guard let result = reply.result else { throw WorkspaceError(message: reply.error ?? "Missing workspace result.") }
                    return result
                })
            }
            String(decoding: data, as: UTF8.self).withCString { receive(id, $0) }
        } catch { completion(.failure(error)) }
        return id
    }

    func cancel(_ id: Int32?) {
        if let id { observers.removeValue(forKey: id) }
        if let id, pending.removeValue(forKey: id) != nil { receive(id, nil) }
    }

    func accept(_ id: Int32, _ data: Data) {
        if let observer = observers[id] {
            struct Update: Decodable { let update: [Item] }
            if let message = try? JSONDecoder().decode(Update.self, from: data) { observer(message.update); return }
            observers.removeValue(forKey: id)
        }
        if id == -1 { stop?() } else if id == 0 { changed?() } else { pending.removeValue(forKey: id)?(data) }
    }
}

private var activeBridge: Bridge?

@_cdecl("workspace_reply")
public func workspaceReply(_ id: Int32, _ text: UnsafePointer<CChar>) {
    let data = Data(bytes: text, count: strlen(text))
    DispatchQueue.main.async { activeBridge?.accept(id, data) }
}

public typealias Shutdown = @convention(c) () -> Void

@MainActor @_cdecl("workspace_run")
public func workspaceRun(_ receive: @escaping Receiver, _ mount: @escaping Mount, _ shutdown: @escaping Shutdown) {
    precondition(Thread.isMainThread)
    let bridge = Bridge(receive, mount)
    activeBridge = bridge
    WorkspaceSession.current = WorkspaceSession(bridge: bridge)
    let token = NotificationCenter.default.addObserver(forName: NSApplication.willTerminateNotification,
                                                        object: nil, queue: .main) { _ in shutdown() }
    NSApplication.shared.setActivationPolicy(.regular)
    WorkspaceApp.main()
    NotificationCenter.default.removeObserver(token)
    WorkspaceSession.current = nil
    activeBridge = nil
}
