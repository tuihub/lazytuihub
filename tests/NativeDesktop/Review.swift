import AppKit
import ScreenCaptureKit

@MainActor @c(review_priority_view)
public func reviewPriorityView() -> UnsafeMutableRawPointer {
    precondition(Thread.isMainThread)
    let slider = NSSlider()
    slider.setAccessibilityLabel("Native priority")
    return Unmanaged.passRetained(slider).toOpaque()
}

private enum ReviewFailure: Error { case missing(String) }

// Same-process accessibility actions can invoke SwiftUI on the calling thread.
@MainActor private struct Controls {
    let application = AXUIElementCreateApplication(getpid())

    private func attribute(_ e: AXUIElement, _ key: String) -> CFTypeRef? {
        var result: CFTypeRef?
        guard AXUIElementCopyAttributeValue(e, key as CFString, &result) == .success else { return nil }
        return result
    }
    func role(_ e: AXUIElement) -> String { attribute(e, "AXRole") as? String ?? "" }
    func strings(_ e: AXUIElement) -> [String] {
        ["AXTitle", "AXDescription", "AXValue"].compactMap { attribute(e, $0) as? String }
    }
    func children(_ e: AXUIElement) -> [AXUIElement] {
        attribute(e, "AXChildren") as? [AXUIElement] ?? []
    }
    private func first(in roots: [AXUIElement], matching: (AXUIElement) -> Bool) -> AXUIElement? {
        var pending = Array(roots.reversed())
        var visited = Set<AXUIElement>()
        while let element = pending.popLast() {
            guard visited.insert(element).inserted, role(element) != "AXApplication" else { continue }
            if matching(element) { return element }
            pending.append(contentsOf: children(element).reversed())
        }
        return nil
    }
    func find(_ role: String, _ label: String? = nil, containing: Bool = false, in root: AXUIElement? = nil)
        -> AXUIElement?
    {
        let roots = root.map { [$0] } ?? (attribute(application, "AXWindows") as? [AXUIElement] ?? [])
        return first(in: roots) { e in
            self.role(e) == role
                && (label.map { value in strings(e).contains { containing ? $0.contains(value) : $0 == value } } ?? true)
        }
    }
    func focusInput(_ title: String, in sheet: AXUIElement) -> Bool {
        let field = first(in: [sheet]) { e in
            guard role(e) == "AXTextField" else { return false }
            let label = attribute(e, "AXTitleUIElement")
            return strings(e).contains(title) || label.map { strings($0 as! AXUIElement).contains(title) } == true
        }
        guard let field else { return false }
        return AXUIElementSetAttributeValue(field, "AXFocused" as CFString, kCFBooleanTrue) == .success
    }
    func press(_ button: AXUIElement) -> Bool {
        AXUIElementPerformAction(button, "AXPress" as CFString) == .success
    }
    func enabled(_ button: AXUIElement) -> Bool { attribute(button, "AXEnabled") as? Bool == true }
    func frame(_ e: AXUIElement) -> CGRect? {
        guard let origin = attribute(e, "AXPosition"), let size = attribute(e, "AXSize") else { return nil }
        var p = CGPoint.zero
        var s = CGSize.zero
        guard AXValueGetValue(origin as! AXValue, .cgPoint, &p), AXValueGetValue(size as! AXValue, .cgSize, &s) else {
            return nil
        }
        return CGRect(origin: p, size: s)
    }
    func rows(_ list: AXUIElement) -> [AXUIElement] { attribute(list, "AXRows") as? [AXUIElement] ?? [] }
    func select(_ titles: [String], list: String) -> Bool {
        guard let list = find("AXOutline", list) else { return false }
        let targets = rows(list).filter { row in titles.contains { find("AXStaticText", $0, in: row) != nil } }
        guard targets.count == titles.count else { return false }
        return AXUIElementSetAttributeValue(list, "AXSelectedRows" as CFString, targets as CFArray) == .success
    }
    func hasText(_ text: String) -> Bool { find("AXStaticText", text) != nil }
    func selected(_ list: AXUIElement) -> [String] {
        (attribute(list, "AXSelectedRows") as? [AXUIElement] ?? []).compactMap { row in
            find("AXStaticText", in: row).flatMap { strings($0).last }
        }
    }
}

@MainActor
private final class Review {
    let output: URL
    let controls = Controls()
    let name = "Native acceptance game"
    init(output: URL) { self.output = output }

    func wait<T>(_ description: String, interval: Duration = .milliseconds(60), _ find: () async -> T?) async throws
        -> T
    {
        let until = Date().addingTimeInterval(12)
        repeat {
            if let value = await find() { return value }
            try await Task.sleep(for: interval)
        } while Date() < until
        throw ReviewFailure.missing(description)
    }
    func descendants(_ root: NSView) -> [NSView] { [root] + root.subviews.flatMap(descendants) }
    func element(_ role: String, _ label: String? = nil, in root: AXUIElement? = nil) async throws -> AXUIElement {
        try await wait(label ?? role) { self.controls.find(role, label, in: root) }
    }
    func select(_ titles: [String], list: String = "Navigation") async throws {
        _ = try await wait("select " + titles.joined(separator: ", ")) {
            self.controls.select(titles, list: list) ? true : nil
        }
    }
    func click(_ label: String, in root: AXUIElement? = nil) async throws {
        let item = try await wait(label) { () -> AXUIElement? in
            guard let b = self.controls.find("AXButton", label, in: root),
                self.controls.enabled(b)
            else { return nil }
            return b
        }
        guard controls.press(item) else { throw ReviewFailure.missing("press " + label) }
    }

    func waitForSidebar(shown: Bool) async throws {
        _ = try await wait(shown ? "sidebar shown" : "sidebar hidden") {
            guard let toolbar = self.controls.find("AXToolbar"),
                self.controls.find("AXButton", shown ? "Hide Sidebar" : "Show Sidebar", in: toolbar) != nil
            else { return nil as Bool? }
            return (self.controls.find("AXOutline", "Navigation") != nil) == shown ? true : nil
        }
    }

    func checkSidebarResize(_ window: NSWindow, shown: Bool, resize: () -> Void) async throws {
        guard let root = window.contentView,
            let list = descendants(root).compactMap({ $0 as? NSTableView }).first(where: {
                $0.accessibilityLabel() == "Items"
            })
        else { throw ReviewFailure.missing("item list for sidebar transition") }
        func leadingEdge() -> CGFloat { list.convert(list.bounds.origin, to: root).x.rounded() }
        try await checkTransition(
            "sidebar list position", increases: shown,
            expectsMotion: !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion,
            measure: leadingEdge, change: resize)
        try await waitForSidebar(shown: shown)
    }

    func checkTransition(
        _ label: String, increases: Bool, expectsMotion: Bool?,
        measure: () -> CGFloat, change: () throws -> Void
    ) async throws {
        let start = measure()
        var positions = [start]
        var lastChange = ContinuousClock.now
        try change()
        let end = try await wait(label, interval: .milliseconds(16)) { () -> CGFloat? in
            let x = measure()
            if x != positions.last {
                positions.append(x)
                lastChange = .now
            }
            return x != start && lastChange.duration(to: .now) >= .milliseconds(100) ? x : nil
        }
        let movedThrough = positions.contains { min(start, end) < $0 && $0 < max(start, end) }
        guard increases ? end > start : end < start, expectsMotion.map({ $0 == movedThrough }) ?? true
        else { throw ReviewFailure.missing("\(label): \(positions)") }
    }

    func checkSidebarToggle() async throws {
        let toolbar = try await element("AXToolbar")
        let nav = try await element("AXOutline", "Navigation")
        let hide = try await element("AXButton", "Hide Sidebar", in: toolbar)
        guard let list = controls.frame(nav), let toggle = controls.frame(hide),
            toggle.midX >= list.midX, toggle.midX <= list.maxX
        else { throw ReviewFailure.missing("toggle at trailing edge of expanded sidebar") }
        try await click("Hide Sidebar", in: toolbar)
        let show = try await element("AXButton", "Show Sidebar", in: toolbar)
        let reload = try await element("AXButton", "Reload", in: toolbar)
        guard let collapsed = controls.frame(show), let action = controls.frame(reload),
            collapsed.midX < action.minX
        else { throw ReviewFailure.missing("visible leading toggle when sidebar is collapsed") }
        try await click("Show Sidebar", in: toolbar)
        _ = try await element("AXOutline", "Navigation")
    }

    func menuItem(_ title: String, _ menu: NSMenu) async throws -> NSMenuItem {
        try await wait("menu command " + title) {
            menu.delegate?.menuNeedsUpdate?(menu)
            menu.update()
            return menu.item(withTitle: title)
        }
    }
    func fill(_ title: String, _ value: String, sheet: NSWindow) async throws -> NSTextField {
        let panel = try await element("AXSheet")
        let editor = try await wait("field editor for " + title) {
            guard self.controls.focusInput(title, in: panel) else { return nil as NSTextView? }
            return sheet.firstResponder as? NSTextView
        }
        guard let field = editor.delegate as? NSTextField else { throw ReviewFailure.missing("editing " + title) }
        editor.selectAll(nil)
        editor.insertText(value, replacementRange: editor.selectedRange())
        return field
    }
    func run() async throws {
        let window = try await wait("workspace window") { NSApp.windows.first { $0.isVisible && $0.canBecomeMain } }
        let env = ProcessInfo.processInfo.environment
        if let username = env["Access__AdminUser"], let password = env["Access__AdminPassword"] {
            try await account(window, username, password)
        } else {
            try await workspace(window)
        }
        try Data("passed\n".utf8).write(to: output.appendingPathComponent("result"))
        window.close()
    }

    func workspace(_ window: NSWindow) async throws {
        try await select(["Reader"])
        let field = try await wait("compact Reader search field") {
            guard let item = window.toolbar?.visibleItems?.last as? NSSearchToolbarItem,
                item.searchField.searchTextBounds.width < item.searchField.searchButtonBounds.width,
                item.searchField.currentEditor() == nil
            else { return nil as NSSearchField? }
            return item.searchField
        }
        guard let actions = NSApp.mainMenu?.item(withTitle: "Actions")?.submenu else {
            throw ReviewFailure.missing("Actions menu")
        }
        _ = try await menuItem("Add Subscription…", actions)
        try await checkSidebarToggle()
        window.toolbar?.isVisible = false
        let subscribe = try await menuItem("Add Subscription…", actions)
        guard subscribe.isEnabled else { throw ReviewFailure.missing("action with toolbar hidden") }
        actions.performActionForItem(at: actions.index(of: subscribe))
        let sheet = try await wait("subscription sheet") { window.attachedSheet }
        let url = try await fill("Feed URL", "invalid feed URL", sheet: sheet)
        try await click("Add Subscription", in: element("AXSheet"))
        _ = try await wait("validation retains editable draft") {
            let error = self.controls.find("AXStaticText", "absolute HTTP or HTTPS feed URI", containing: true)
            return error != nil && url.stringValue == "invalid feed URL" && url.isEditable ? true : nil
        }
        guard let feed = ProcessInfo.processInfo.environment["WORKSPACE_REVIEW_FEED"] else {
            throw ReviewFailure.missing("RSS fixture")
        }
        _ = try await fill("Feed URL", feed, sheet: sheet)
        _ = try await fill("Title (optional)", "Workspace Journal", sheet: sheet)
        try await click("Add Subscription", in: element("AXSheet"))
        _ = try await wait("subscription saved") { window.attachedSheet == nil ? true : nil }
        window.makeKey()
        if !window.isKeyWindow { NSApp.activate(ignoringOtherApps: true) }
        _ = try await wait("key workspace for keyboard shortcut") { window.isKeyWindow ? true : nil }
        if let edit = NSApp.mainMenu?.item(withTitle: "Edit")?.submenu { _ = try await menuItem("Find…", edit) }
        let shortcut = NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: .command,
            timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber, context: nil,
            characters: "f", charactersIgnoringModifiers: "f", isARepeat: false, keyCode: 3)
        guard let shortcut, NSApp.mainMenu?.performKeyEquivalent(with: shortcut) == true else {
            throw ReviewFailure.missing("Find shortcut")
        }
        try await checkSearch(window, field: field)
        let source = try await wait("persisted source") {
            self.descendants(window.contentView!).compactMap { $0 as? NSPopUpButton }.first {
                $0.itemTitles.contains("Workspace Journal")
            }
        }
        if let menu = source.menu, let item = menu.item(withTitle: "Workspace Journal") {
            menu.performActionForItem(at: menu.index(of: item))
        }
        try await click("Fetch Articles")
        try await click("Mark as Read")
        _ = try await wait("persisted read state") {
            guard self.controls.hasText("Marked as read.") else { return nil as Bool? }
            return self.controls.find("AXButton", "Mark as Read") == nil ? true : nil
        }
        try await snapshotAfterLayout(window, "reader.png")
        try await select(["Games"])
        try await click("Add Game…")
        let game = try await wait("game sheet") { window.attachedSheet }
        _ = try await fill("Title", name, sheet: game)
        try await click("Add Game", in: element("AXSheet"))
        let heading = try await element("AXHeading", name)
        try await checkFilters(window, heading)
        try await snapshotAfterLayout(window, "games.png")
        let frame = window.frame
        let appearance = window.appearance
        window.appearance = NSAppearance(named: .darkAqua)
        try await checkSidebarResize(window, shown: false) { window.setContentSize(.init(width: 700, height: 440)) }
        guard let items = controls.find("AXOutline", "Items"), controls.selected(items) == [name],
            controls.find("AXHeading", name) != nil
        else { throw ReviewFailure.missing("selected game after resize") }
        try await checkFilters(window, heading)
        try await snapshotAfterLayout(window, "games-dark-narrow.png")
        try await checkSidebarResize(window, shown: true) { window.setFrame(frame, display: true) }
        window.appearance = appearance

        try await checkSidebarResize(window, shown: false) { window.setContentSize(.init(width: 700, height: 440)) }
        try await click("Show Sidebar", in: element("AXToolbar"))
        try await waitForSidebar(shown: true)
        try await click("Hide Sidebar", in: element("AXToolbar"))
        try await waitForSidebar(shown: false)
        window.setFrame(frame, display: true)
        try await waitForSidebar(shown: false)
        try await click("Show Sidebar", in: element("AXToolbar"))
        try await waitForSidebar(shown: true)
        try await select(["Operations"])
        try await select(["games · list"], list: "Items")
        try await click("List")
        _ = try await wait("capability result") {
            let texts = self.descendants(window.contentView!).compactMap { $0 as? NSTextView }
            if texts.contains(where: { $0.string.contains(self.name) }) { return true }
            return self.controls.find("AXStaticText", self.name, containing: true) != nil
                || self.controls.find("AXTextArea", self.name, containing: true) != nil ? true : nil
        }
        try await select(["dao · clean"], list: "Items")
        try await click("Clean…")
        let confirm = try await element("AXSheet")
        _ = try await element(
            "AXStaticText", "Expired records in tables managed by retention will be permanently deleted.", in: confirm)
        let clean = try await element("AXButton", "Clean", in: confirm)
        guard let panel = window.attachedSheet, panel.defaultButtonCell?.title != "Clean",
            controls.enabled(clean)
        else { throw ReviewFailure.missing("deliberate cleanup confirmation") }
        try await click("Cancel", in: confirm)
        _ = try await wait("cancel cleanup") { window.attachedSheet == nil ? true : nil }
        print("Passed: sidebar, search, menus, RSS, game storage and forms.")
        try await transfers(window, actions)
    }

    func checkSearch(_ window: NSWindow, field initialField: NSSearchField) async throws {
        var field = initialField
        func focusedEditor() async throws -> NSTextView {
            try await wait("focused Reader search at the trailing end of the toolbar") {
                guard let item = window.toolbar?.visibleItems?.last as? NSSearchToolbarItem, item.searchField === field,
                    field.placeholderString?.contains("Reader") == true
                else { return nil }
                return field.currentEditor() as? NSTextView
            }
        }
        let editor = try await focusedEditor()
        editor.insertText("example", replacementRange: editor.selectedRange())
        let list = try await wait("list to receive focus") {
            self.descendants(window.contentView!).compactMap { $0 as? NSTableView }.first
        }
        window.makeFirstResponder(list)
        let frame = window.frame
        window.setContentSize(.init(width: 540, height: window.contentLayoutRect.height))
        func visibleQuery() -> NSSearchField? {
            guard let field = (window.toolbar?.visibleItems?.last as? NSSearchToolbarItem)?.searchField,
                field.currentEditor() == nil, field.stringValue == "example",
                field.searchTextBounds.width > field.searchButtonBounds.width,
                self.controls.hasText("No results for “example”.")
            else { return nil }
            return field
        }
        _ = try await wait("unfocused search keeps its visible query") { visibleQuery() }
        window.setFrame(frame, display: true)
        try await select(["Games"])
        _ = try await wait("Games has its own empty search") {
            guard let item = window.toolbar?.visibleItems?.last as? NSSearchToolbarItem else { return nil as Bool? }
            return item.searchField.placeholderString?.contains("Games") == true && item.searchField.stringValue.isEmpty
                ? true : nil
        }
        try await select(["Reader"])
        field = try await wait("restored Reader query is visible without focus") { visibleQuery() }
        window.makeFirstResponder(field)
        let editing = try await focusedEditor()
        editing.selectAll(nil)
        editing.deleteBackward(nil)
        _ = try await wait("empty focused search stays expanded") {
            field.stringValue.isEmpty && field.currentEditor() != nil
                && field.searchTextBounds.width > field.searchButtonBounds.width
                ? true : nil
        }
        func width() -> CGFloat { (field.layer?.presentation()?.bounds.width ?? field.bounds.width).rounded() }
        let expectsMotion: Bool? = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion ? nil : true
        try await checkTransition(
            "empty search folds on blur", increases: false, expectsMotion: expectsMotion, measure: width
        ) {
            window.makeFirstResponder(list)
        }
        guard field.searchTextBounds.width < field.searchButtonBounds.width else {
            throw ReviewFailure.missing("compact search icon")
        }
        try await checkTransition(
            "clicking the search icon unfolds the field", increases: true, expectsMotion: expectsMotion, measure: width
        ) {
            let point = field.convert(CGPoint(x: field.bounds.midX, y: field.bounds.midY), to: nil)
            for type in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
                guard
                    let event = NSEvent.mouseEvent(
                        with: type, location: point, modifierFlags: [],
                        timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
                        context: nil,
                        eventNumber: 0, clickCount: 1, pressure: 1)
                else { throw ReviewFailure.missing("search click") }
                NSApp.postEvent(event, atStart: false)
            }
        }
        _ = try await focusedEditor()
    }

    func transfers(_ window: NSWindow, _ actions: NSMenu) async throws {
        try await select(["Transfers"])
        let pause = try await menuItem("Pause Selected", actions)
        let tool = try await element("AXButton", "Pause Selected", in: element("AXToolbar"))
        guard !pause.isEnabled, !controls.enabled(tool) else {
            throw ReviewFailure.missing("empty selection disables batch")
        }
        try await select(["Alpha", "Beta"], list: "Items")
        _ = try await wait("selected batch enabled in toolbar and menu") {
            actions.delegate?.menuNeedsUpdate?(actions)
            actions.update()
            window.toolbar?.validateVisibleItems()
            guard let current = self.controls.find("AXButton", "Pause Selected") else { return nil as Bool? }
            return self.controls.enabled(current) && actions.item(withTitle: "Pause Selected")?.isEnabled == true
                ? true : nil
        }
        _ = try await wait("plugin-owned priority view") {
            self.descendants(window.contentView!).compactMap { $0 as? NSSlider }.first {
                $0.accessibilityLabel() == "Native priority"
            }
        }
        try await click("Pause Selected")
        let list = try await element("AXOutline", "Items")
        _ = try await wait("live reorder retains both selections") {
            guard let first = self.controls.rows(list).first,
                self.controls.find("AXStaticText", "Gamma", in: first) != nil
            else { return nil as Bool? }
            return Set(self.controls.selected(list)) == ["Alpha", "Beta"] ? true : nil
        }
        try await select(["Gamma"], list: "Items")
        _ = try await wait("partial failure preserves newer selection") {
            guard self.controls.rows(list).count == 2, self.controls.selected(list) == ["Gamma"] else {
                return nil as Bool?
            }
            return self.controls.hasText("Alpha paused. Beta needs another attempt.") ? true : nil
        }
        print("Passed: live selection, partial batch failure and plugin NSView.")
    }

    func checkFilters(_ window: NSWindow, _ heading: AXUIElement) async throws {
        guard let screen = NSScreen.screens.first else { throw ReviewFailure.missing("window screen") }
        let content = window.convertToScreen(window.contentLayoutRect)
        let bounds = CGRect(
            x: content.minX, y: screen.frame.maxY - content.maxY, width: content.width, height: content.height)
        guard let title = controls.frame(heading), bounds.contains(title) else {
            throw ReviewFailure.missing("heading below toolbar")
        }
        for label in ["Library", "Sort"] {
            let caption = try await element("AXStaticText", label + ":")
            guard let text = controls.frame(caption),
                let button = controls.find("AXPopUpButton", label),
                let box = controls.frame(button), bounds.contains(text), bounds.contains(box), text.maxX <= box.minX + 1
            else { throw ReviewFailure.missing("visible filter caption and picker: " + label) }
        }
    }

    func account(_ window: NSWindow, _ username: String, _ password: String) async throws {
        let nav = try await element("AXOutline", "Navigation")
        _ = try await wait("signed-out navigation") { self.controls.rows(nav).count == 1 ? true : nil }
        try await select(["Sign In"])
        try await click("Sign In…")
        let sheet = try await wait("sign-in sheet") { window.attachedSheet }
        _ = try await fill("Username", username, sheet: sheet)
        guard let secret = descendants(sheet.contentView!).compactMap({ $0 as? NSSecureTextField }).first,
            secret.stringValue.isEmpty
        else { throw ReviewFailure.missing("empty secure password field") }
        _ = try await fill("Password", password, sheet: sheet)
        try await click("Sign In", in: element("AXSheet"))
        _ = try await wait("signed in") {
            self.controls.rows(nav).count > 1 && window.attachedSheet == nil ? true : nil
        }
        try await select(["Operations"])
        try await select(["Sign Out"], list: "Items")
        try await click("Sign Out")
        _ = try await wait("logout removes privileged pages") { self.controls.rows(nav).count == 1 ? true : nil }
        try await select(["Sign In"])
        print("Passed: secure sign-in, gated navigation and sign-out.")
    }
    func snapshotAfterLayout(_ window: NSWindow, _ file: String) async throws {
        try await Task.sleep(nanoseconds: 250_000_000)
        guard let content = try? await SCShareableContent.currentProcess else {
            print("Window capture unavailable in this session.")
            return
        }
        guard let own = content.windows.first(where: { $0.windowID == CGWindowID(window.windowNumber) }) else {
            print("Window composition unavailable; functional checks continue.")
            return
        }
        let config = SCStreamConfiguration()
        config.width = Int(own.frame.width * window.backingScaleFactor)
        config.height = Int(own.frame.height * window.backingScaleFactor)
        config.showsCursor = false
        let filter = SCContentFilter(desktopIndependentWindow: own)
        do {
            let image = try await SCScreenshotManager.captureImage(contentFilter: filter, configuration: config)
            let bitmap = NSBitmapImageRep(cgImage: image)
            try bitmap.representation(using: .png, properties: [:])?.write(to: output.appendingPathComponent(file))
        } catch { print("Window capture unavailable: \(error.localizedDescription)") }
    }
}

@c(schedule_workspace_review)
public func scheduleReview() {
    DispatchQueue.main.async {
        Task { @MainActor in
            guard let path = ProcessInfo.processInfo.environment["WORKSPACE_REVIEW_OUTPUT"] else { exit(1) }
            do { try await Review(output: URL(fileURLWithPath: path)).run() } catch {
                FileHandle.standardError.write(Data("Native desktop review failed: \(error)\n".utf8))
                exit(1)
            }
        }
    }
}
