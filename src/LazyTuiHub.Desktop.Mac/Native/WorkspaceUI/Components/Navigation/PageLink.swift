import SwiftUI

struct PageLink: Decodable {
    let title: String
    let filters: [String: String]
    var description: String?
}

struct PageLinkButton: View {
    let link: PageLink
    let workspace: WorkspaceSession

    var body: some View {
        Button(link.title) { workspace.openFilters(link.filters) }.buttonStyle(.link)
    }
}

struct BreadcrumbData: Decodable {
    let ancestors: [PageLink]
    let current: String
}
struct PaginationData: Decodable { let previous, next: PageLink? }

struct BreadcrumbTrail: View {
    let data: BreadcrumbData
    let workspace: WorkspaceSession
    var body: some View {
        WrappingLayout(horizontalSpacing: 8, verticalSpacing: 4) {
            ForEach(Array(data.ancestors.enumerated()), id: \.offset) { _, link in
                PageLinkButton(link: link, workspace: workspace)
                Image(systemName: "chevron.right").imageScale(.small).foregroundStyle(.tertiary).accessibilityHidden(
                    true)
            }
            Text(data.current).foregroundStyle(.secondary)
        }.font(.callout)
    }
}

struct PagePagination: View {
    let data: PaginationData
    let workspace: WorkspaceSession
    var body: some View {
        HStack {
            if let link = data.previous { destination(link, forward: false) }
            Spacer()
            if let link = data.next { destination(link, forward: true) }
        }
    }
    private func destination(_ link: PageLink, forward: Bool) -> some View {
        Button {
            workspace.openFilters(link.filters)
        } label: {
            HStack {
                if !forward { Image(systemName: "arrow.left") }
                VStack(alignment: forward ? .trailing : .leading) {
                    Text(forward ? "Next" : "Previous").font(.caption).foregroundStyle(.secondary)
                    Text(link.title)
                }
                if forward { Image(systemName: "arrow.right") }
            }
        }.buttonStyle(.link)
    }
}

struct ExternalResourceLink: View {
    let title: String
    let destination: URL
    var body: some View {
        Link(destination: destination) {
            HStack(spacing: 3) {
                Text(title).lineLimit(2).truncationMode(.middle)
                Image(systemName: "arrow.up.right").font(.caption2.weight(.semibold))
            }
        }
    }
}
