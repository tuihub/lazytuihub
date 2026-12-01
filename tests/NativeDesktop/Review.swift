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
    func find(
        _ role: String, _ label: String? = nil, containing: Bool = false,
        in root: AXUIElement? = nil
    )
        -> AXUIElement?
    {
        let roots = root.map { [$0] } ?? (attribute(application, "AXWindows") as? [AXUIElement] ?? [])
        return first(in: roots) { e in
            guard self.role(e) == role else { return false }
            guard let label else { return true }
            let title = attribute(e, "AXTitleUIElement").map { strings($0 as! AXUIElement) } ?? []
            return (strings(e) + title).contains { containing ? $0.contains(label) : $0 == label }
        }
    }
    func focusInput(_ title: String, in sheet: AXUIElement) -> Bool {
        guard let field = find("AXTextField", title, in: sheet) else { return false }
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
        guard let list = find("AXOutline", list) ?? find("AXTable", list) else { return false }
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

    private func gallery(_ window: NSWindow) async throws {
        try await resize(window, width: 1320, height: 820)
        try await select(["Grid"])
        try await checkGrid(columns: 4)
        try await click("320 pt")
        try await checkGrid(columns: 2)
        try await select(["Button"])
        try await click("Save")
        _ = try await element("AXStaticText", "Invoked save")
        try await click("C# usage")
        _ = try await wait("compiled button expression") {
            self.controls.find("AXStaticText", "new UiButton", containing: true)
        }
        try await followSection("Long labels")
        guard let field = window.toolbar?.items.compactMap({ $0 as? NSSearchToolbarItem }).first?.searchField else {
            throw ReviewFailure.missing("catalogue search")
        }
        window.makeFirstResponder(field)
        let editor = try await wait("catalogue search editor") { field.currentEditor() as? NSTextView }
        editor.insertText("overflow", replacementRange: editor.selectedRange())
        let result = try await element("AXLink", "Action group")
        guard controls.press(result) else { throw ReviewFailure.missing("open search result") }
        _ = try await element("AXButton", "Edit")
        try await select(["Reader"])
        try await click("Open reader")
        _ = try await element("AXStaticText", "An atlas of evening walks")
        try closeSpecimen()
        _ = try await element("AXButton", "Open reader")
    }

    private func checkGrid(columns: Int) async throws {
        _ = try await wait("six cells arranged in " + String(columns) + " equal columns") {
            let frames = (1...6).compactMap { index in
                self.controls.find("AXStaticText", "Cell " + String(index)).flatMap(self.controls.frame)
            }
            guard frames.count == 6 else { return nil as Bool? }
            let starts = Set(frames.map { Int($0.minX.rounded()) })
            let rows = Set(frames.map { Int($0.minY.rounded()) })
            return starts.count == columns && rows.count == (frames.count + columns - 1) / columns ? true : nil
        }
    }

    private func followSection(_ title: String) async throws {
        let target = try await element("AXHeading", title)
        let before = controls.frame(target)?.minY
        let link = try await wait(title + " section link") {
            self.controls.find("AXLink", title) ?? self.controls.find("AXButton", title)
        }
        guard controls.press(link), let before else { throw ReviewFailure.missing("follow " + title) }
        _ = try await wait("scroll to " + title) {
            guard let moved = self.controls.frame(target)?.minY else { return nil as Bool? }
            return moved < before - 1 ? true : nil
        }
    }

    private func closeSpecimen() throws {
        guard
            let child = NSApp.windows.first(where: {
                $0.isVisible && $0.identifier?.rawValue != "workspace" && $0.canBecomeMain && !$0.isSheet
            })
        else { throw ReviewFailure.missing("separate specimen window") }
        child.close()
    }

    func waitForSidebar(shown: Bool) async throws {
        _ = try await wait(shown ? "sidebar shown" : "sidebar hidden") {
            guard let toolbar = self.controls.find("AXToolbar"),
                self.controls.find("AXButton", shown ? "Hide Sidebar" : "Show Sidebar", in: toolbar) != nil
            else { return nil as Bool? }
            return (self.controls.find("AXOutline", "Navigation") != nil) == shown ? true : nil
        }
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
        window.setFrame(NSRect(origin: window.frame.origin, size: .init(width: 1120, height: 700)), display: true)
        window.makeKeyAndOrderFront(nil)
        NSApp.activate()
        let env = ProcessInfo.processInfo.environment
        do {
            if env["WORKSPACE_REVIEW_GALLERY"] == "1" {
                try await gallery(window)
            } else if let username = env["Access__AdminUser"], let password = env["Access__AdminPassword"] {
                try await account(window, username, password)
            } else {
                try await workspace(window)
            }
        } catch {
            let windows = NSApp.windows.filter(\.isVisible).map { "\($0.title) \($0.frame.size)" }.joined(
                separator: ", ")
            var controlsText = [windows, "Responder " + String(describing: window.firstResponder)]
            var visited = Set<AXUIElement>()
            func describe(_ element: AXUIElement) {
                guard visited.insert(element).inserted else { return }
                let frame = controls.frame(element).map(NSStringFromRect) ?? ""
                controlsText.append(
                    controls.role(element) + " " + controls.strings(element).joined(separator: " | ") + " " + frame)
                for child in controls.children(element) { describe(child) }
            }
            if let root = controls.find("AXWindow") { describe(root) }
            try controlsText.joined(separator: "\n").write(
                to: output.appendingPathComponent("failure-controls.txt"), atomically: true, encoding: .utf8)
            try await snapshotAfterLayout(window, "failure.png")
            throw error
        }
        window.close()
        if env["WORKSPACE_REVIEW_GALLERY"] != "1", env["Access__AdminUser"] == nil {
            guard NSApp.isRunning else { throw ReviewFailure.missing("closing the workspace keeps the host alive") }
            _ = NSApp.delegate?.applicationShouldHandleReopen?(NSApp, hasVisibleWindows: false)
            _ = try await wait("reopened workspace") {
                NSApp.windows.first { $0.isVisible && $0.identifier?.rawValue == "workspace" }
            }
        }
        try Data("passed\n".utf8).write(to: output.appendingPathComponent("result"))
        NSApp.terminate(nil)
    }

    func workspace(_ window: NSWindow) async throws {
        NSApp.appearance = NSAppearance(named: .aqua)
        try await select(["Unread"])
        _ = try await element("AXButton", "Add First Subscription…")
        try await snapshotAfterLayout(window, "empty-workspace.png")
        guard let actions = NSApp.mainMenu?.item(withTitle: "Actions")?.submenu else {
            throw ReviewFailure.missing("Actions menu")
        }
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
        window.toolbar?.isVisible = true
        try await checkSidebarToggle()
        try await select(["Unread"])
        _ = try await element("AXHeading", "A native workspace")
        if let list = descendants(window.contentView!).compactMap({ $0 as? NSTableView }).first(where: {
            $0.accessibilityLabel() == "Items"
        }) {
            window.makeFirstResponder(list)
        }
        try await snapshotAfterLayout(window, "reader.png")
        try await inspectReaderWidths(window)
        try await click("Mark as Read")
        _ = try await wait("persisted read state") {
            guard self.controls.hasText("Marked as read.") else { return nil as Bool? }
            return self.controls.find("AXButton", "Mark as Read") == nil ? true : nil
        }
        try await select(["All Games"])
        NSApp.appearance = NSAppearance(named: .darkAqua)
        _ = try await element("AXHeading", "CLANNAD")
        try await snapshotAfterLayout(window, "games.png")
        NSApp.appearance = NSAppearance(named: .aqua)
        try await click("Edit Metadata…")
        let editing = try await wait("metadata sheet") { window.attachedSheet }
        try await snapshotAfterLayout(editing, "metadata-sheet.png")
        try await click("Cancel", in: element("AXSheet"))
        try await captureSettings(window)
        try await inspectNarrowShelf(window)
        try await click("Add Game…")
        let game = try await wait("game sheet") { window.attachedSheet }
        _ = try await fill("Title", name, sheet: game)
        try await click("Add Game", in: element("AXSheet"))
        _ = try await element("AXHeading", name)
        let operations = try await openOperations()
        try await select(["games · list"], list: "Items")
        try await click("List")
        _ = try await wait("capability result") {
            guard let surface = self.controls.find("AXWindow", "Run Operation") else { return nil as Bool? }
            return self.controls.find("AXStaticText", self.name, containing: true, in: surface) != nil
                || self.controls.find("AXTextArea", self.name, containing: true, in: surface) != nil ? true : nil
        }
        try await select(["dao · clean"], list: "Items")
        try await click("Clean…")
        let confirm = try await element("AXSheet")
        _ = try await element(
            "AXStaticText", "Expired records in tables managed by retention will be permanently deleted.", in: confirm)
        let clean = try await element("AXButton", "Clean", in: confirm)
        guard let panel = operations.attachedSheet, panel.defaultButtonCell?.title != "Clean",
            controls.enabled(clean)
        else { throw ReviewFailure.missing("deliberate cleanup confirmation") }
        try await click("Cancel", in: confirm)
        _ = try await wait("cancel cleanup") { operations.attachedSheet == nil ? true : nil }
        print("Passed: sidebar, search, menus, RSS, game storage and forms.")
        operations.close()
        window.makeKeyAndOrderFront(nil)
        try await transfers(window, actions)
        try await select(["All Articles"])
        _ = try await element("AXHeading", "A native workspace")
        try await reviewSearch(window)
    }

    private func resize(_ window: NSWindow, width: CGFloat, height: CGFloat) async throws {
        // A live drag keeps requesting the target as each split view releases its minimum width.
        var settled: ContinuousClock.Instant?
        _ = try await wait("window width " + String(describing: width)) {
            if window.frame.width != width {
                settled = nil
                window.setContentSize(.init(width: width, height: height))
            } else if let settled {
                if settled.duration(to: .now) >= .milliseconds(400) { return true }
            } else {
                settled = .now
            }
            return nil as Bool?
        }
    }
    private func inspectReaderWidths(_ window: NSWindow) async throws {
        let frame = window.frame
        for width in [1720, 979, 720, 719, 980] {
            try await resize(window, width: CGFloat(width), height: 680)
            try await waitForSidebar(shown: width >= 980)
            _ = try await wait("Reader columns at " + String(width)) {
                (self.controls.find("AXHeading", "A native workspace") != nil) == (width >= 720) ? true : nil
            }
            if width == 1720 { try await snapshotAfterLayout(window, "reader-wide.png") }
        }
        window.setFrame(frame, display: true)
    }
    private func key(_ window: NSWindow, code: UInt16, text: String, modifiers: NSEvent.ModifierFlags = []) throws {
        for type in [NSEvent.EventType.keyDown, .keyUp] {
            guard
                let event = NSEvent.keyEvent(
                    with: type, location: .zero, modifierFlags: modifiers,
                    timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber, context: nil,
                    characters: text, charactersIgnoringModifiers: text, isARepeat: false, keyCode: code)
            else {
                throw ReviewFailure.missing("keyboard event")
            }
            if code == 53 {
                NSApp.sendEvent(event)
            } else {
                window.sendEvent(event)
            }
        }
    }
    private func inspectNarrowShelf(_ window: NSWindow) async throws {
        let original = window.frame
        for width in [1720, 959, 760, 759, 960] {
            try await resize(window, width: CGFloat(width), height: 680)
            try await waitForSidebar(shown: width >= 960)
            _ = try await wait("Games inspector at " + String(width)) {
                (self.controls.find("AXHeading", "CLANNAD") != nil) == (width >= 760) ? true : nil
            }
            if width == 1720 { try await snapshotAfterLayout(window, "games-wide.png") }
        }
        try await resize(window, width: 560, height: 560)
        try await waitForSidebar(shown: false)
        _ = try await wait("single-column navigation") {
            self.controls.find("AXHeading", "CLANNAD") == nil ? true : nil
        }
        let grid = try await wait("three posters in a 560 pt window") {
            guard window.frame.width == 560,
                let grid = self.descendants(window.contentView!).compactMap({ $0 as? NSCollectionView }).first,
                let layout = grid.collectionViewLayout
            else { return nil as NSCollectionView? }
            let frames = (0..<4).compactMap {
                layout.layoutAttributesForItem(at: IndexPath(item: $0, section: 0))?.frame
            }
            return frames.count == 4 && frames[0].minY == frames[2].minY && frames[3].minY > frames[2].minY ? grid : nil
        }
        window.makeFirstResponder(grid)
        for i in 1...13 {
            try key(window, code: 125, text: "\u{f701}", modifiers: [.function, .numericPad])
            _ = try await wait("keyboard selection in game shelf row " + String(i)) {
                grid.selectionIndexPaths.first?.item == i * 3 ? true : nil
            }
        }
        try key(window, code: 36, text: "\r")
        _ = try await element("AXHeading", "Studio collection 34")
        try await snapshotAfterLayout(window, "narrow-detail.png")
        try key(window, code: 53, text: "\u{1b}")
        _ = try await wait("return to the fortieth cover") {
            guard let restored = window.firstResponder as? NSCollectionView,
                let selected = restored.selectionIndexPaths.first,
                let frame = restored.collectionViewLayout?.layoutAttributesForItem(at: selected)?.frame
            else { return nil as Bool? }
            return selected.item == 39 && restored.visibleRect.intersects(frame) ? true : nil
        }
        try key(window, code: 124, text: "\u{f703}", modifiers: [.function, .numericPad])
        try key(window, code: 36, text: "\r")
        _ = try await element("AXHeading", "Studio collection 35")
        try key(window, code: 53, text: "\u{1b}")
        guard let field = window.toolbar?.items.compactMap({ $0 as? NSSearchToolbarItem }).first?.searchField else {
            throw ReviewFailure.missing("game search")
        }
        window.makeFirstResponder(field)
        let editor = try await wait("game search editor") { field.currentEditor() as? NSTextView }
        editor.insertText("小镇家族", replacementRange: editor.selectedRange())
        _ = try await wait("one alias result beside unobstructed grid and sort controls") {
            guard let shelf = self.descendants(window.contentView!).compactMap({ $0 as? NSCollectionView }).first,
                shelf.numberOfSections > 0, shelf.numberOfItems(inSection: 0) == 1,
                self.controls.find("AXStaticText", "小镇家族", containing: true) != nil,
                let toolbar = self.controls.find("AXToolbar")
            else { return nil as Bool? }
            // AppKit extends the hit targets of adjacent buttons beyond their toolbar item bounds.
            @MainActor func itemFrame(_ role: String, _ title: String? = nil) -> CGRect? {
                self.controls.children(toolbar).first { self.controls.find(role, title, in: $0) != nil }
                    .flatMap { self.controls.frame($0) }
            }
            guard let picker = itemFrame("AXMenuButton", "Library view"),
                let menu = itemFrame("AXMenuButton", "Sort and filter"), let search = itemFrame("AXTextField")
            else { return nil as Bool? }
            return picker.maxX <= menu.minX && menu.maxX <= search.minX ? true : nil
        }
        try await snapshotAfterLayout(window, "games-narrow-search.png")
        editor.selectAll(nil)
        editor.deleteBackward(nil)
        window.setFrame(original, display: true)
        try await waitForSidebar(shown: true)
    }
    private func captureSettings(_ window: NSWindow) async throws {
        try await click("Settings")
        let tab = try await wait("sources settings tab") {
            self.controls.find("AXRadioButton", "Sources") ?? self.controls.find("AXButton", "Sources")
        }
        guard controls.press(tab) else { throw ReviewFailure.missing("open source settings") }
        _ = try await element("AXHeading", "Online game accounts")
        let settings = try await wait("Sources window") {
            NSApp.windows.first { $0.isVisible && $0 !== window && $0.title == "Sources" }
        }
        try await snapshotAfterLayout(settings, "sources-settings.png")
        settings.close()
        window.makeKeyAndOrderFront(nil)
    }
    private func reviewSearch(_ window: NSWindow) async throws {
        if let edit = NSApp.mainMenu?.item(withTitle: "Edit")?.submenu { _ = try await menuItem("Find…", edit) }
        let shortcut = NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: .command,
            timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber, context: nil,
            characters: "f", charactersIgnoringModifiers: "f", isARepeat: false, keyCode: 3)
        guard let shortcut, NSApp.mainMenu?.performKeyEquivalent(with: shortcut) == true else {
            throw ReviewFailure.missing("Find shortcut")
        }
        try await checkSearch(window)
    }
    func checkSearch(_ window: NSWindow) async throws {
        func focusedEditor(_ interaction: String) async throws -> (NSSearchField, NSTextView) {
            try await wait(interaction + " focuses the trailing Reader search field") {
                guard let field = (window.toolbar?.visibleItems?.last as? NSSearchToolbarItem)?.searchField,
                    field.placeholderString?.contains("Reader") == true,
                    let editor = field.currentEditor() as? NSTextView
                else { return nil }
                return (field, editor)
            }
        }
        let (_, editor) = try await focusedEditor("Find")
        editor.insertText("example", replacementRange: editor.selectedRange())
        let list = try await wait("list to receive focus") {
            self.descendants(window.contentView!).compactMap { $0 as? NSTableView }.first
        }
        window.makeFirstResponder(list)
        let frame = window.frame
        window.setContentSize(.init(width: 560, height: window.contentLayoutRect.height))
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
        try await select(["All Games"])
        _ = try await wait("Games has its own empty search") {
            guard let item = window.toolbar?.visibleItems?.last as? NSSearchToolbarItem else { return nil as Bool? }
            return item.searchField.placeholderString?.contains("Games") == true && item.searchField.stringValue.isEmpty
                ? true : nil
        }
        try await select(["All Articles"])
        let field = try await wait("restored Reader query is visible without focus") { visibleQuery() }
        window.makeFirstResponder(field)
        let (_, editing) = try await focusedEditor("Refocusing the query")
        editing.selectAll(nil)
        editing.deleteBackward(nil)
        _ = try await wait("empty focused search stays expanded") {
            field.stringValue.isEmpty && field.currentEditor() != nil
                && field.searchTextBounds.width > field.searchButtonBounds.width
                ? true : nil
        }
        let currentList = try await wait("restored article list after clearing search") {
            guard self.controls.find("AXHeading", "A native workspace") != nil else { return nil as NSTableView? }
            return self.descendants(window.contentView!).compactMap { $0 as? NSTableView }.first {
                $0.accessibilityLabel() == "Items"
            }
        }
        func width() -> CGFloat {
            guard let live = window.toolbar?.items.compactMap({ $0 as? NSSearchToolbarItem }).first?.searchField else {
                return 0
            }
            return (live.layer?.presentation()?.bounds.width ?? live.bounds.width).rounded()
        }
        let expectsMotion: Bool? = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion ? nil : true
        try await checkTransition(
            "empty search folds on blur", increases: false, expectsMotion: expectsMotion, measure: width
        ) {
            window.makeFirstResponder(currentList)
        }
        guard field.searchTextBounds.width < field.searchButtonBounds.width else {
            throw ReviewFailure.missing("compact search icon")
        }
        try await checkTransition(
            "clicking the search icon unfolds the field", increases: true, expectsMotion: expectsMotion, measure: width
        ) {
            if let toolbar = controls.find("AXToolbar"), let button = controls.find("AXButton", "Search", in: toolbar) {
                guard controls.press(button) else { throw ReviewFailure.missing("activate toolbar search") }
            } else {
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
        }
        _ = try await focusedEditor("Clicking the search icon")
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

    func openOperations() async throws -> NSWindow {
        guard let tools = NSApp.mainMenu?.item(withTitle: "Tools")?.submenu else {
            throw ReviewFailure.missing("Tools menu")
        }
        let run = try await menuItem("Run Operation…", tools)
        tools.performActionForItem(at: tools.index(of: run))
        return try await wait("operation window") {
            NSApp.windows.first { $0.identifier?.rawValue == "operations" && $0.isVisible }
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
        let operations = try await openOperations()
        try await select(["Sign Out"], list: "Items")
        try await click("Sign Out")
        operations.close()
        window.makeKeyAndOrderFront(nil)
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
