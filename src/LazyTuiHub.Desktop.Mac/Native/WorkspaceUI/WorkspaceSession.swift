import SwiftUI

struct WorkspaceState: Decodable {
    let destinations: [Choice]
    let page: String?
    let search: String
    let choices: [String: String]
    let content: CollectionPage
    let selection: [String]
    let detail: Detail?
    let resultText: String?
    let form: FormRequest?
    let notice, formError: String
    let loading, applying, submitting: Bool
    let returnToList: Int64
}

@MainActor @Observable
final class WorkspaceSession {
    static var current: WorkspaceSession?
    private let bridge: Bridge
    private var state: WorkspaceState?
    private var started = false
    private var pageSlot: Slot?
    private var detailSlot: Slot?
    private(set) var customPage: NSView?
    private(set) var customDetail: NSView?
    var findRequest = 0

    private struct Slot: Equatable {
        let page, name, item: String
    }

    init(bridge: Bridge) { self.bridge = bridge }

    func present(_ next: WorkspaceState) {
        let previousNotice = notice
        state = next
        let pageView = next.page.flatMap { page in next.content.customView.map { Slot(page: page, name: $0, item: "") }
        }
        let detailView = next.page.flatMap { page in
            next.detail?.customView.map { Slot(page: page, name: $0, item: selectedItem ?? "") }
        }
        if pageSlot != pageView {
            pageSlot = pageView
            customPage = pageView.flatMap { bridge.custom(page: $0.page, slot: $0.name, item: $0.item) }
        }
        if detailSlot != detailView {
            detailSlot = detailView
            customDetail = detailView.flatMap { bridge.custom(page: $0.page, slot: $0.name, item: $0.item) }
        }
        if previousNotice != notice, !notice.isEmpty, let window = NSApp.mainWindow {
            NSAccessibility.post(
                element: window, notification: .announcementRequested,
                userInfo: [.announcement: notice, .priority: NSAccessibilityPriorityLevel.medium.rawValue])
        }
    }

    var destinations: [Choice] { state?.destinations ?? [] }
    var page: String? { state?.page }
    var title: String { destinations.first { $0.id == page }?.title ?? "LazyTuiHub" }
    var search: String { state?.search ?? "" }
    var empty: String { state?.content.empty ?? "" }
    var cursor: String { state?.content.next ?? "" }
    var notice: String { state?.notice ?? "" }
    var formError: String { state?.formError ?? "" }
    var filters: [Filter] { state?.content.filters ?? [] }
    var choices: [String: String] { state?.choices ?? [:] }
    var visibleRows: [Item] { state?.content.items ?? [] }
    var multiple: Bool { state?.content.selectionActions != nil }
    var selection: Set<String> { Set(state?.selection ?? []) }
    var selectedItem: String? { state?.selection.first }
    var detail: Detail? { state?.detail }
    var resultText: String? { state?.resultText }
    var form: FormRequest? { state?.form }
    var submitting: Bool { state?.submitting == true }
    var focusListRequest: Int64 { state?.returnToList ?? 0 }
    var canAct: Bool { page != nil && form == nil && !submitting }
    var canReload: Bool { page != nil && form == nil && state?.loading == false }
    var busy: Bool { state?.loading == true || state?.applying == true || submitting }

    var commands: [WorkspaceCommand] {
        let symbols = ["ActionIconAdd": "plus", "ActionIconDownload": "arrow.down.circle"]
        return (state?.content.actions ?? []).map { action in
            WorkspaceCommand(
                id: action.id, title: action.commandTitle, symbol: action.icon.flatMap { symbols[$0] },
                isEnabled: { self.canAct }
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

    func start() {
        guard !started else { return }
        started = true
        bridge.send("start")
    }
    func openPage(_ id: String) { bridge.send("open", key: id) }
    func load(append: Bool = false) { bridge.send("load", append: append) }
    func filterText(_ value: String) { bridge.send("search", value: value) }
    func setFilter(_ id: String, value: String) { bridge.send("filter", key: id, value: value) }
    func select(_ ids: Set<String>) { bridge.send("select", selected: Array(ids)) }
    func perform(_ action: Action, item: String) { bridge.send("perform", key: action.id, value: item) }
    func submit(_ fields: [String: String]) { bridge.send("submit", fields: fields) }
    func dismissForm() { if form != nil { bridge.send("dismiss") } }
}
