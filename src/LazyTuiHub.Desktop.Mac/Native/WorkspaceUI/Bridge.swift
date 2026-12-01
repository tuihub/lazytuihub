import SwiftUI

public typealias Receiver = @convention(c) (UnsafePointer<CChar>) -> Void

public typealias Mount =
    @convention(c) (UnsafePointer<CChar>, UnsafePointer<CChar>, UnsafePointer<CChar>) -> UnsafeMutableRawPointer?

struct Choice: Identifiable, Decodable, Equatable {
    let id, title: String
    var icon: String? = nil
    var commands: [Choice]?
    var copyValue: String?
    var count: Int?
    var section: String?
    var family: String?
    var groups: [Filter]?
}
struct Field: Identifiable, Decodable {
    let id, title: String
    let secret: Bool
    let value, kind, sourceValue, sourceLabel: String?
    let choices: [Choice]?
}
struct Action: Identifiable, Decodable {
    let id, title: String
    let fields: [Field]?
    let icon, dataLossNotice, role: String?
    let enabled: Bool
    var opensSheet: Bool { !(fields ?? []).isEmpty || dataLossNotice != nil }
    var commandTitle: String { title + (opensSheet ? "…" : "") }
}
struct Filter: Identifiable, Decodable, Equatable {
    let id, title: String
    let choices: [Choice]
    let sidebar: Bool?
    let titleForSources: String?, addSource: Choice?
}
struct Byline: Decodable, Equatable {
    let source: String, published: String?, unread: Bool
}
struct Shelf: Decodable, Equatable {
    let artwork, sources: String?, minutes: Int?, lastPlayed, release: String?
    let aliases: [String]?, categories: [Choice]?
    let detection: String?, needsMatch: Bool?
}
struct Run: Decodable { let text: String, link: String? }
struct Block: Decodable { let kind: String, runs: [Run], image: String? }
struct Record: Identifiable, Decodable {
    let id, title, text: String
    let icon, attribution: String?
    let connected: Bool?
    let status: String?
    let actions: [Action]?
}
struct DetailSection: Decodable {
    let title: String
    let records: [Record]
}
struct Item: Identifiable, Decodable, Equatable {
    let id, title, subtitle: String
    var byline: Byline?
    var shelf: Shelf?
    var progress: Double? = nil
    var icon: String? = nil
}
struct CollectionPage: Decodable {
    let items: [Item], empty: String
    let presentation: String?
    let document: Document?
    let emptyAction: Choice?
    let total: Int?, sections: [DetailSection]?
    let selectionActions, settingsLinks: [Choice]?
    let actions: [Action]?, filters: [Filter]?, next: String?, customView: String?
}
struct Detail: Decodable {
    let byline: Byline?
    let inspector: Inspector?
    let title, text: String
    let blocks: [Block]?, sections: [DetailSection]?, link: String?
    let actions: [Action]?
    let customView: String?
}
private struct Intent: Encodable {
    let surface, kind, key, value: String
    let append: Bool
    let selected: [String]
    let fields: [String: String]
}

@MainActor
final class Bridge {
    let surface: String
    private let receive: Receiver
    private let mount: Mount
    init(_ surface: String, _ receive: @escaping Receiver, _ mount: @escaping Mount) {
        self.surface = surface
        self.receive = receive
        self.mount = mount
    }

    func send(
        _ kind: String, key: String = "", value: String = "", append: Bool = false,
        selected: [String] = [], fields: [String: String] = [:]
    ) {
        let intent = Intent(
            surface: surface, kind: kind, key: key, value: value, append: append, selected: selected, fields: fields)
        do {
            let data = try JSONEncoder().encode(intent)
            String(decoding: data, as: UTF8.self).withCString(receive)
        } catch { NSApp.presentError(error) }
    }

    func child(_ surface: String) -> Bridge { Bridge(surface, receive, mount) }

    func custom(slot: String, item: String) -> NSView? {
        guard let pointer = mount(surface, slot, item) else { return nil }
        return Unmanaged<NSView>.fromOpaque(pointer).takeRetainedValue()
    }
}

private struct SceneUpdate: Decodable {
    let surface, location, httpIdentity: String
    let state: WorkspaceState?, browser: URL?, accountAction: String?
}

@MainActor @c(workspace_update)
public func workspaceUpdate(_ text: UnsafePointer<CChar>?) {
    guard let text else {
        NSApp.terminate(nil)
        return
    }
    do {
        let state = try JSONDecoder().decode(SceneUpdate.self, from: Data(bytes: text, count: strlen(text)))
        let session = WorkspaceSession.sessions[state.surface]
        session?.location = state.location
        session?.httpIdentity = state.httpIdentity
        session?.accountAction = state.accountAction
        if let next = state.state { session?.present(next) }
        if let url = state.browser, url.scheme == "https" { NSWorkspace.shared.open(url) }
    } catch { NSApp.presentError(error) }
}

public typealias Shutdown = @convention(c) () -> Void

@MainActor @c(workspace_run)
public func workspaceRun(_ receive: @escaping Receiver, _ mount: @escaping Mount, _ shutdown: @escaping Shutdown) {
    precondition(Thread.isMainThread)
    for surface in ["workspace", "settings", "operations", "diagnostics"] {
        WorkspaceSession.sessions[surface] = WorkspaceSession(bridge: Bridge(surface, receive, mount))
    }
    WorkspaceDelegate.shutdown = shutdown
    NSApplication.shared.setActivationPolicy(.regular)
    WorkspaceApp.main()
    WorkspaceDelegate.shutdown = nil
    WorkspaceSession.sessions.removeAll()
}

@c(workspace_stopped)
public func workspaceStopped() {
    // AppKit waits for deferred termination in its modal run loop.
    RunLoop.main.perform(inModes: [.modalPanel, .common]) {
        MainActor.assumeIsolated { NSApp.reply(toApplicationShouldTerminate: true) }
    }
    CFRunLoopWakeUp(CFRunLoopGetMain())
}
