import SwiftUI

struct ComponentView: View {
    let component: Component
    let workspace: WorkspaceSession

    @ViewBuilder var body: some View {
        switch component {
        case .article(let detail): ArticleReader(detail: detail, horizontalPadding: 18)
        case .group(let title, let children, let arrangement):
            ComponentGroup(title: title, children: children, arrangement: arrangement, workspace: workspace)
        case .workspacePane(let key, let title, let showsNavigation):
            EmbeddedWorkspace(parent: workspace, key: key, title: title, showsNavigation: showsNavigation).id(key)
        case .text(let text, let style, let symbol):
            ComponentText(text: text, style: style, symbol: symbol)
        case .button(let action, let prominent, let iconOnly):
            CommandButton(action: action, prominent: prominent, iconOnly: iconOnly, perform: perform)
                .disabled(!workspace.canAct)
        case .menu(_, let actions, .some(let target)):
            ComponentView(component: target, workspace: workspace).contentShape(Rectangle()).contextMenu {
                CommandItems(actions: actions, perform: perform)
            }
        case .menu(let title, let actions, nil):
            CommandMenuView(title: title, actions: actions, perform: perform).disabled(!workspace.canAct)
        case .actions(let group):
            ActionGroupView(group: group, prominent: true, perform: perform).disabled(!workspace.canAct)
        case .input(let field, let error, let live, let enabled):
            ComponentInput(field: field, error: error, live: live) { workspace.setFilter(field.id, value: $0) }
                .disabled(!enabled)
        case .picker(let field, let style):
            ComponentPicker(field: field, style: style, workspace: workspace)
        case .control(let control):
            ValueControlView(control: control) { id, value in workspace.setFilter(id, value: value) }
        case .container(let title, let children, let style):
            ComponentContainer(title: title, style: style) {
                ComponentGroup(title: "", children: children, arrangement: "Stack", workspace: workspace)
            }
        case .divider: Divider()
        case .list(let data): ComponentList(data: data, workspace: workspace)
        case .descriptions(let records): DescriptionList(records: records) { EmptyView() }
        case .form(let fields): InlineForm(fields: fields, workspace: workspace)
        case .breadcrumbs(let data): BreadcrumbTrail(data: data, workspace: workspace)
        case .pagination(let data): PagePagination(data: data, workspace: workspace)
        case .external(let title, let url): ExternalResourceLink(title: title, destination: url)
        case .toast(let message, let retry): ComponentToast(message: message, retry: retry, perform: perform)
        case .tabs(let pages): TabPages(data: pages, workspace: workspace)
        case .frame(let child, let alignment, let padding):
            ComponentView(component: child, workspace: workspace).padding(padding)
                .frame(
                    maxWidth: .infinity,
                    alignment: alignment == "Center" ? .center : alignment == "Trailing" ? .trailing : .leading)
        case .table(let table):
            ComponentTable(data: table) { workspace.setFilter(table.id, value: $0 ?? "") }
        case .badge(let text, let symbol, let tone):
            HStack(spacing: 4) {
                if let symbol { Image(systemName: ComponentSymbol.name(symbol)) }
                Text(text)
            }.font(.caption.weight(.medium)).padding(.horizontal, 7).padding(.vertical, 2)
                .foregroundStyle(ComponentText.color(tone)).background(
                    ComponentText.color(tone).opacity(0.12), in: Capsule())
        case .feedback(let feedback):
            FeedbackView(content: feedback, perform: perform)
        case .progress(let title, let fraction):
            ComponentProgress(title: title, fraction: fraction)
        case .record(let record):
            RecordCard(record: record, workspace: workspace)
        case .poster(let item, let query):
            GameCard(row: item, selected: workspace.selectedItem == item.id, query: query).frame(maxWidth: 148).frame(
                height: 236)
        case .link(let title, let filters):
            PageLinkButton(link: PageLink(title: title, filters: filters), workspace: workspace)
        case .window(let title, let key, let initialAction):
            WindowLinkButton(title: title, key: key, initialAction: initialAction, workspace: workspace)
        case .code(let source, let title):
            CodeView(source: source, title: title)
        }
    }

    private func perform(_ action: Action) { workspace.perform(action, item: "") }

}
