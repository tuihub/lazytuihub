import SwiftUI

@MainActor @Observable
final class WorkspaceSession {
    static var current: WorkspaceSession?
    private let bridge: Bridge
    private var started = false
    private var saved: [String: (selection: Set<String>, search: String, choices: [String: String])] = [:]
    private var navigationRequest: Int32?
    private var loadRequest: Int32?
    private var detailRequest: Int32?
    private var observer: Int32?
    private var batchRequest: Int32?
    private(set) var actionRequest: Int32?
    private var rows: [Item] = []
    private var actions: [Action] = []
    private var selectionActions: [Choice] = []
    private var selectionRevision = 0

    private(set) var destinations: [Choice] = []
    private(set) var page: String?
    private(set) var search = ""
    private(set) var empty = ""
    private(set) var cursor = ""
    private(set) var notice = ""
    private(set) var formError = ""
    private(set) var filters: [Filter] = []
    private(set) var choices: [String: String] = [:]
    private(set) var visibleRows: [Item] = []
    private(set) var multiple = false
    private(set) var selection: Set<String> = []
    private(set) var detail: Detail?
    private(set) var customDetail: NSView?
    private(set) var customPage: NSView?
    private(set) var resultText: String?
    var form: FormRequest?
    var findRequest = 0
    var focusListRequest = 0

    init(bridge: Bridge) {
        self.bridge = bridge
        bridge.stop = { NSApp.terminate(nil) }
        bridge.changed = { [weak self] in self?.navigation() }
    }

    var title: String { destinations.first { $0.id == page }?.title ?? "LazyTuiHub" }
    var selectedItem: String? { visibleRows.first { selection.contains($0.id) }?.id }
    var canAct: Bool { page != nil && form == nil && actionRequest == nil }
    var canReload: Bool { page != nil && form == nil && loadRequest == nil }
    var busy: Bool { loadRequest != nil || batchRequest != nil || actionRequest != nil }

    var commands: [WorkspaceCommand] {
        let symbols = ["ActionIconAdd": "plus", "ActionIconDownload": "arrow.down.circle"]
        return actions.map { action in
            WorkspaceCommand(id: action.id, title: action.commandTitle, symbol: action.icon.flatMap { symbols[$0] },
                             isEnabled: { self.canAct }) { self.perform(action, item: "") }
        } + selectionActions.map { action in
            WorkspaceCommand(id: action.id, title: action.title, symbol: nil,
                             isEnabled: { self.canAct && !self.selection.isEmpty && self.batchRequest == nil }) { self.batch(action) }
        }
    }

    func start() {
        guard !started else { return }
        started = true
        navigation()
    }

    private func navigation() {
        bridge.cancel(navigationRequest)
        saved.removeAll()
        destinations = []
        reset()
        page = nil
        navigationRequest = bridge.request("navigation") { (reply: Result<[Choice], Error>) in
            switch reply {
            case .failure(let error): self.status(error.localizedDescription)
            case .success(let pages):
                self.destinations = pages
                if let first = pages.first { self.openPage(first.id) }
            }
        }
    }

    private func reset() {
        for request in [loadRequest, observer, detailRequest, batchRequest] { bridge.cancel(request) }
        loadRequest = nil
        batchRequest = nil
        dismissForm()
        customPage = nil
        clearDetail()
        rows = []
        visibleRows = []
        selection = []
        actions = []
        selectionActions = []
        filters = []
        empty = ""
        cursor = ""
        notice = ""
    }

    func openPage(_ id: String) {
        guard id != page, destinations.contains(where: { $0.id == id }) else { return }
        if let page { saved[page] = (selection, search, choices) }
        reset()
        page = id
        search = saved[id]?.search ?? ""
        choices = saved[id]?.choices ?? [:]
        load(preferred: saved[id]?.selection)
    }

    func load(append: Bool = false, preferred: Set<String>? = nil) {
        guard let page else { return }
        bridge.cancel(observer)
        bridge.cancel(loadRequest)
        loadRequest = bridge.request("load", page: page, fields: choices, cursor: append ? cursor : "") {
            (reply: Result<CollectionPage, Error>) in
            self.loadRequest = nil
            switch reply {
            case .failure(let error): self.status(error.localizedDescription)
            case .success(let collection):
                if append {
                    let existing = Set(self.rows.map(\.id))
                    self.rows += collection.items.filter { !existing.contains($0.id) }
                } else { self.rows = collection.items }
                self.empty = collection.empty
                self.cursor = collection.next ?? ""
                self.actions = collection.actions ?? []
                self.selectionActions = collection.selectionActions ?? []
                self.multiple = collection.selectionActions != nil
                self.filters = collection.filters ?? []
                self.customPage = self.bridge.custom(page: page, slot: collection.customView)
                if self.customPage == nil {
                    self.showRows(preferred: preferred, refresh: true)
                    self.observe(page)
                }
            }
        }
    }

    private func observe(_ page: String) {
        observer = bridge.request("observe", page: page, fields: choices, updates: { updates in
            self.rows = updates
            self.showRows()
        }) { (result: Result<Bool, Error>) in
            if case .failure(let error) = result { self.status(error.localizedDescription) }
        }
    }

    func filterText(_ value: String) {
        guard search != value else { return }
        search = value
        showRows()
    }

    func setFilter(_ id: String, value: String) {
        guard choices[id] != value else { return }
        choices[id] = value
        load()
    }

    private func showRows(preferred: Set<String>? = nil, refresh: Bool = false) {
        let old = selectedItem
        let index = visibleRows.firstIndex { $0.id == old } ?? 0
        visibleRows = search.isEmpty ? rows : rows.filter {
            $0.title.localizedCaseInsensitiveContains(search) || $0.subtitle.localizedCaseInsensitiveContains(search)
        }
        selection = (preferred ?? selection).intersection(visibleRows.map(\.id))
        if !multiple, selection.isEmpty, !visibleRows.isEmpty {
            selection = [visibleRows[min(index, visibleRows.count - 1)].id]
        }
        if refresh || old != selectedItem { inspect() }
    }

    func select(_ ids: Set<String>) {
        let keys = ids.intersection(visibleRows.map(\.id))
        guard keys != selection, multiple || !keys.isEmpty else { return }
        selectionRevision += 1
        selection = keys
        inspect()
    }

    private func clearDetail() {
        detail = nil
        resultText = nil
        customDetail = nil
    }

    private func inspect() {
        bridge.cancel(detailRequest)
        clearDetail()
        guard let page, let key = selectedItem else { return }
        detailRequest = bridge.request("inspect", page: page, item: key) { (reply: Result<Detail, Error>) in
            switch reply {
            case .failure(let error): self.status(error.localizedDescription)
            case .success(let detail):
                self.detail = detail
                self.customDetail = self.bridge.custom(page: page, slot: detail.customView, item: key)
            }
        }
    }

    private func batch(_ action: Choice) {
        guard let page, !selection.isEmpty, batchRequest == nil else { return }
        let targets = visibleRows.map(\.id).filter(selection.contains)
        let revision = selectionRevision, filters = choices
        batchRequest = bridge.request("batch", page: page, action: action.id, selected: targets) { (reply: Result<BatchResult, Error>) in
            self.batchRequest = nil
            guard filters == self.choices else { return }
            switch reply {
            case .failure(let error): self.status(error.localizedDescription)
            case .success(let outcome):
                if let keys = outcome.select, self.selectionRevision == revision { self.select(Set(keys)) }
                self.status(outcome.notice)
                self.load()
            }
        }
    }

    func perform(_ action: Action, item: String) {
        guard canAct else { return }
        if action.opensSheet { form = FormRequest(action: action, item: item) }
        else { invoke(action, item: item, values: [:]) }
    }

    func dismissForm() {
        bridge.cancel(actionRequest)
        actionRequest = nil
        form = nil
        formError = ""
    }

    func invoke(_ action: Action, item: String, values: [String: String]) {
        guard let page, actionRequest == nil else { return }
        let origin = selectedItem
        formError = ""
        actionRequest = bridge.request("invoke", page: page, item: item, action: action.id,
                                       fields: choices.merging(values) { _, field in field }) { (reply: Result<String, Error>) in
            self.actionRequest = nil
            switch reply {
            case .failure(let error):
                if self.form != nil { self.formError = error.localizedDescription }
                else { self.status(error.localizedDescription) }
            case .success(let message):
                let restore = self.form != nil && self.selectedItem == origin
                self.form = nil
                if page == "operations" || page == "signin" {
                    if self.selectedItem == item { self.resultText = message }
                    self.status("Completed.")
                } else {
                    self.status(message)
                    self.load()
                }
                if restore { self.focusListRequest += 1 }
            }
        }
    }

    private func status(_ message: String) {
        notice = message
        if !message.isEmpty, let window = NSApp.mainWindow {
            NSAccessibility.post(element: window, notification: .announcementRequested,
                userInfo: [.announcement: message, .priority: NSAccessibilityPriorityLevel.medium.rawValue])
        }
    }
}
