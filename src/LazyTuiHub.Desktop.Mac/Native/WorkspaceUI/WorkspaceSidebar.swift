import SwiftUI

struct SidebarRow: Hashable {
    let page: String
    let filter: String
    let value: String
}

extension WorkspaceSession {
    var selectedSidebarRow: SidebarRow? {
        guard let page else { return nil }
        guard let group = destinations.first(where: { $0.id == page })?.groups?.first else {
            return SidebarRow(page: page, filter: "", value: "")
        }
        return SidebarRow(
            page: page,
            filter: group.id,
            value: choices[group.id] ?? group.choices.first?.id ?? ""
        )
    }

}

struct WorkspaceSidebar: View {
    let workspace: WorkspaceSession
    let onboarding: Bool
    var showsFooter = true
    @Environment(\.openSettings) private var openSettings

    var body: some View {
        List(selection: selectionBinding) {
            ForEach(visibleDestinations) { page in
                if let group = page.groups?.first {
                    destinationSections(page: page, group: group)
                } else {
                    Label(page.title, systemImage: page.symbol)
                        .tag(SidebarRow(page: page.id, filter: "", value: ""))
                }
            }
        }
        .listStyle(.sidebar)
        .accessibilityLabel("Navigation")
        .safeAreaInset(edge: .bottom, spacing: 0) {
            if showsFooter { footer }
        }
    }

    private var visibleDestinations: [Choice] {
        workspace.destinations.filter { $0.id != "operations" || $0.title == "Sign In" }
    }

    private var selectionBinding: Binding<SidebarRow?> {
        Binding(
            get: { workspace.selectedSidebarRow },
            set: { value in
                guard let value else { return }
                if value.filter.isEmpty {
                    workspace.openPage(value.page)
                } else if workspace.document != nil && value.page == workspace.page {
                    workspace.openFilters([value.filter: value.value])
                } else {
                    workspace.open(value.page, filter: value.filter, value: value.value)
                }
            }
        )
    }

    @ViewBuilder
    private func destinationSections(page: Choice, group: Filter) -> some View {
        let primaryChoices =
            onboarding
            ? Array(group.choices.prefix(1))
            : group.choices.filter { group.titleForSources == nil || $0.copyValue == nil }

        if primaryChoices.contains(where: { $0.section != nil }) {
            ForEach(
                primaryChoices.map { $0.section ?? page.title }.reduce(into: [String]()) {
                    if !$0.contains($1) { $0.append($1) }
                }, id: \.self
            ) { heading in
                Section {
                    ForEach(primaryChoices.filter { ($0.section ?? page.title) == heading }) { child in
                        sidebarChoice(child, page: page, group: group)
                    }
                } header: {
                    let first = primaryChoices.first { ($0.section ?? page.title) == heading }
                    VStack(alignment: .leading, spacing: 4) {
                        if let family = first?.family,
                            primaryChoices.first(where: { $0.family == family })?.section == heading
                        {
                            Text(family).font(.headline).foregroundStyle(.primary).padding(.top, 8)
                        }
                        Text(heading)
                    }
                }
            }
        } else {
            Section(page.title) {
                ForEach(primaryChoices) { child in
                    sidebarChoice(child, page: page, group: group)
                }
                if onboarding, let add = group.addSource {
                    Button {
                        workspace.openAction(page.id, filter: group.id, value: "", action: add.id)
                    } label: {
                        Label(add.title, systemImage: "plus")
                            .foregroundStyle(.secondary)
                    }
                    .buttonStyle(.plain)
                }
            }

        }

        if !onboarding, let sourcesTitle = group.titleForSources {
            let sourceChoices = group.choices.filter { $0.copyValue != nil }
            Section {
                ForEach(sourceChoices) { child in
                    sidebarChoice(child, page: page, group: group)
                }
                if sourceChoices.isEmpty, let add = group.addSource {
                    Button {
                        workspace.openAction(page.id, filter: group.id, value: "", action: add.id)
                    } label: {
                        Label(add.title, systemImage: "plus")
                            .foregroundStyle(.secondary)
                    }
                    .buttonStyle(.plain)
                }
            } header: {
                HStack(spacing: 4) {
                    Text(sourcesTitle)
                    Spacer()
                    if let add = group.addSource, !sourceChoices.isEmpty {
                        Button {
                            workspace.openAction(page.id, filter: group.id, value: "", action: add.id)
                        } label: {
                            Image(systemName: "plus")
                                .font(.caption.weight(.semibold))
                                .foregroundStyle(.secondary)
                        }
                        .buttonStyle(.plain)
                        .padding(.trailing, 4)
                        .accessibilityLabel(add.title)
                        .help(add.title)
                    }
                }
            }
        }
    }

    private func sidebarChoice(_ child: Choice, page: Choice, group: Filter) -> some View {
        let isWarning = child.id == "Needs match" || child.icon == "exclamationmark.triangle"
        let hasWarningCount = isWarning && (child.count ?? 0) > 0
        let symbolName = child.id == "Needs match" ? "exclamationmark.square" : (child.icon ?? page.symbol)

        return Label {
            Text(child.title)
                .lineLimit(1)
        } icon: {
            if child.family == nil || child.icon != nil {
                Image(systemName: ComponentSymbol.name(symbolName))
                    .foregroundStyle(hasWarningCount ? AnyShapeStyle(.orange) : AnyShapeStyle(.secondary))
            }
        }
        .badge(child.count ?? 0)
        .tag(SidebarRow(page: page.id, filter: group.id, value: child.id))
        .contextMenu {
            ForEach(child.commands ?? []) { action in
                Button(action.title) {
                    workspace.openAction(page.id, filter: group.id, value: child.id, action: action.id)
                }
            }
            if let address = child.copyValue {
                if child.commands?.isEmpty == false { Divider() }
                Button("Copy Address") {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(address, forType: .string)
                }
            }
        }
    }

    private var footer: some View {
        VStack(spacing: 0) {
            Divider()
            HStack(spacing: 7) {
                Circle()
                    .fill(workspace.connection == "connected" ? Color.green : Color.orange)
                    .frame(width: 7, height: 7)
                    .accessibilityLabel(workspace.connection)
                if WorkspaceSession.sessions["settings"]?.submitting == true {
                    ProgressView()
                        .controlSize(.mini)
                        .accessibilityLabel("Source operation in progress")
                }
                Text(workspace.location.contains("://") ? workspace.location : "Local · " + workspace.location)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
                    .truncationMode(.middle)
                    .help(workspace.location)
                Spacer(minLength: 4)
                Button("Settings", systemImage: "gearshape", action: openSettings.callAsFunction)
                    .labelStyle(.iconOnly)
                    .buttonStyle(.borderless)
                    .foregroundStyle(.secondary)
                    .help("Settings (⌘,)")
            }
            .padding(.horizontal, 12)
            .frame(height: 36)
        }
    }
}
