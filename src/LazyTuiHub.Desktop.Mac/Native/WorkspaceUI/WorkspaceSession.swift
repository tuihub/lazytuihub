import SwiftUI

struct WorkspaceState: Decodable {
    let destinations: [Choice]
    let page: String?
    let connection: String
    let search: String
    let choices: [String: String]
    let content: CollectionPage
    let selection: [String]
    let detail: Detail?
    let resultText: String?
    let form: FormRequest?
    let notice, formError: String
    let retryAppend: Bool?
    let loading, applying, submitting: Bool
    let returnToList: Int64
}

@MainActor @Observable
final class WorkspaceSession {
    static var sessions: [String: WorkspaceSession] = [:]
    static var current: WorkspaceSession? { sessions["workspace"] }
    @ObservationIgnored var shelfOffset: CGFloat?
    var accountAction: String?
    static func requestAccount(_ action: String) {
        guard let settings = sessions["settings"] else { return }
        settings.start()
        settings.bridge.send("open-action", key: "account", value: "access/" + action)
    }
    var httpIdentity: String?
    var location = "Local workspace"
    private let bridge: Bridge
    private var state: WorkspaceState?
    private var started = false
    private var suspended = false
    private var pageSlot: Slot?
    private var detailSlot: Slot?
    private(set) var customPage: NSView?
    private(set) var customDetail: NSView?
    private var noticeDismissed = false
    var findRequest = 0
    var inspectorVisible = true
    var tableView = false
    var focusCycle = 0

    var surfaceKind: WorkspaceSurfaceKind { WorkspaceSurfaceKind(presentation: presentation) }
    var presentation: String? { state?.content.presentation }
    var document: Document? { state?.content.document }
    private(set) var documentNavigation = 0
    func openFilters(_ fields: [String: String]) {
        documentNavigation += 1
        dismissNotice()
        if let page { bridge.send("navigate", key: page, fields: fields) }
    }
    var emptyAction: Choice? { state?.content.emptyAction }
    var pageActions: [Action] { state?.content.actions ?? [] }
    var retryAppend: Bool? { state?.retryAppend }
    var settingsLinks: [Choice] { state?.content.settingsLinks ?? [] }
    var visibleNotice: String { noticeDismissed ? "" : notice }

    func dismissNotice() {
        noticeDismissed = true
    }

    func showSettings(_ link: Choice) {
        guard let settings = Self.sessions["settings"], let page else { return }
        settings.start()
        if link.id.isEmpty {
            settings.openPage(page)
        } else {
            settings.bridge.send("open-action", key: page, value: link.id)
        }
    }

    var loading: Bool { state?.loading == true }
    func open(_ id: String, filter: String, value: String) { bridge.send("open", key: id, fields: [filter: value]) }
    func openAction(_ page: String, filter: String, value: String, action: String) {
        bridge.send("open-action", key: page, value: action, fields: [filter: value])
    }
    func lookup(_ fields: [String: String]) { bridge.send("lookup", fields: fields) }
    func prefetch(_ row: Item) {
        guard !loading, !cursor.isEmpty, visibleRows.suffix(5).contains(where: { $0.id == row.id }) else { return }
        load(append: true)
    }

    private struct Slot: Equatable {
        let page, name, item: String
    }

    init(bridge: Bridge) { self.bridge = bridge }

    func present(_ next: WorkspaceState) {
        let previousNotice = notice
        let earlierError = formError
        let earlierConnection = connection
        let wasSubmitting = submitting
        if next.page != page || next.choices != choices || next.search != search { shelfOffset = nil }
        if next.notice != previousNotice || (wasSubmitting && !next.submitting && !next.notice.isEmpty) {
            noticeDismissed = false
        }
        state = next
        let pageView = next.page.flatMap { page in next.content.customView.map { Slot(page: page, name: $0, item: "") }
        }
        let detailView = next.page.flatMap { page in
            next.detail?.customView.map { Slot(page: page, name: $0, item: selectedItem ?? "") }
        }
        if pageSlot != pageView {
            pageSlot = pageView
            customPage = pageView.flatMap { bridge.custom(slot: $0.name, item: $0.item) }
        }
        if detailSlot != detailView {
            detailSlot = detailView
            customDetail = detailView.flatMap { bridge.custom(slot: $0.name, item: $0.item) }
        }
        var announcement = previousNotice != notice ? notice : ""
        if earlierError != formError && !formError.isEmpty { announcement = formError }
        if earlierConnection != connection {
            switch connection {
            case "offline": announcement = "Workspace offline."
            case "signin": announcement = "Sign in to reconnect."
            default: announcement = "Workspace connected."
            }
        }
        if !announcement.isEmpty, let window = NSApp.keyWindow {
            NSAccessibility.post(
                element: window, notification: .announcementRequested,
                userInfo: [.announcement: announcement, .priority: NSAccessibilityPriorityLevel.medium.rawValue])
        }
    }

    var destinations: [Choice] { state?.destinations ?? [] }
    var page: String? { state?.page }
    var title: String { destinations.first { $0.id == page }?.title ?? "LazyTuiHub" }
    var search: String { state?.search ?? "" }
    var empty: String { state?.content.empty ?? "" }
    var total: Int? { state?.content.total }
    var sections: [DetailSection] { state?.content.sections ?? [] }
    var cursor: String { state?.content.next ?? "" }
    var notice: String { state?.notice ?? "" }
    var formError: String { state?.formError ?? "" }
    var filters: [Filter] { state?.content.filters ?? [] }
    var choices: [String: String] { state?.choices ?? [:] }
    var visibleRows: [Item] { state?.content.items ?? [] }
    var multiple: Bool { state?.content.selectionActions != nil }
    var selection: Set<String> { Set(state?.selection ?? []) }
    var selectedItem: String? { state?.selection.first }
    var selectedRow: Item? { visibleRows.first { $0.id == selectedItem } }
    var detail: Detail? { state?.detail }
    var resultText: String? { state?.resultText }
    var form: FormRequest? { state?.form }
    var submitting: Bool { state?.submitting == true }
    var focusListRequest: Int64 { state?.returnToList ?? 0 }
    var connection: String { state?.connection ?? "connected" }
    var canAct: Bool {
        (connection == "connected" || (bridge.surface == "settings" && page == "account") || title == "Sign In")
            && page != nil && form == nil
            && !submitting
    }
    var canReload: Bool { page != nil && form == nil && state?.loading == false }
    var busy: Bool { state?.loading == true || state?.applying == true || submitting }

    var commands: [WorkspaceCommand] {
        let symbols = ["ActionIconAdd": "plus", "ActionIconDownload": "arrow.down.circle"]
        return (state?.content.actions ?? []).map { action in
            WorkspaceCommand(
                id: action.id, title: action.commandTitle, symbol: action.icon.flatMap { symbols[$0] },
                isEnabled: { self.canAct && action.enabled }
            ) { self.perform(action, item: "") }
        }
            + (state?.content.selectionActions ?? []).map { action in
                WorkspaceCommand(
                    id: action.id, title: action.title, symbol: nil,
                    isEnabled: { self.canAct && !self.selection.isEmpty && self.state?.applying == false }
                ) {
                    self.bridge.send("batch", key: action.id)
                }
            }
    }

    func relaunch(_ mode: String, value: String = "") { bridge.send("relaunch", key: mode, value: value) }
    func start() {
        if suspended {
            suspended = false
            load()
            return
        }
        guard !started else { return }
        started = true
        bridge.send("start")
    }
    func suspend() {
        suspended = true
        bridge.send("suspend")
    }
    func makeWindow(_ surface: String) -> WorkspaceSession { WorkspaceSession(bridge: bridge.child(surface)) }
    func openWindow(_ route: ComponentWindowRoute) {
        var fields = ["parent": route.parent, "page": route.page]
        fields["action"] = route.initialAction
        bridge.send("start-window", key: route.key, value: route.title, fields: fields)
    }
    func closeWindow() { bridge.send("close-window") }
    var surface: String { bridge.surface }
    func openPage(_ id: String) { bridge.send("open", key: id) }
    func load(append: Bool = false) { bridge.send("load", append: append) }
    func filterText(_ value: String) { bridge.send("search", value: value) }
    func setFilter(_ id: String, value: String) { bridge.send("filter", key: id, value: value) }
    func select(_ ids: Set<String>) { bridge.send("select", selected: Array(ids)) }
    func perform(_ action: Action, item: String) {
        if action.enabled { bridge.send("perform", key: action.id, value: item) }
    }
    func submit(_ fields: [String: String]) { bridge.send("submit", fields: fields) }
    func cancel() { bridge.send("dismiss") }
    func dismissForm() { if form != nil { bridge.send("dismiss") } }
}
