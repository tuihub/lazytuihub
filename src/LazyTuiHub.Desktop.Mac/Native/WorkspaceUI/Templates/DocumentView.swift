import SwiftUI

struct DocumentView: View {
    let document: Document
    let workspace: WorkspaceSession
    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        GeometryReader { viewport in
            page.frame(width: viewport.size.width, height: viewport.size.height, alignment: .topLeading)
        }
    }

    private var page: some View {
        VStack(alignment: .leading, spacing: 0) {
            ScrollViewReader { reader in
                ScrollView {
                    VStack(alignment: .leading, spacing: 22) {
                        VStack(alignment: .leading, spacing: 6) {
                            if let trail = document.breadcrumbs {
                                HStack {
                                    BreadcrumbTrail(data: trail, workspace: workspace)
                                    Spacer()
                                    if let reset = document.reset { PageLinkButton(link: reset, workspace: workspace) }
                                }
                            }
                            Text(document.title).font(.largeTitle.bold()).accessibilityAddTraits(.isHeader)
                            if let contract = document.contract {
                                Text(contract).font(.caption.monospaced()).foregroundStyle(.secondary)
                            }
                            Text(document.summary).foregroundStyle(.secondary).textSelection(.enabled)
                        }
                        if document.cards {
                            ForEach(families, id: \.self) { family in
                                if !family.isEmpty {
                                    Text(family).font(.title2.bold()).accessibilityAddTraits(.isHeader)
                                }
                                LazyVGrid(
                                    columns: [GridItem(.adaptive(minimum: 288), spacing: 16, alignment: .topLeading)],
                                    alignment: .leading, spacing: 16
                                ) {
                                    sectionViews(document.sections.filter { ($0.family ?? "") == family })
                                }
                            }
                        } else {
                            if document.contract != nil && document.sections.count >= 3 {
                                VStack(alignment: .leading, spacing: 6) {
                                    Text("On this page").font(.caption.weight(.semibold)).foregroundStyle(.secondary)
                                    WrappingLayout(horizontalSpacing: 16, verticalSpacing: 6) {
                                        ForEach(Array(document.sections.enumerated()), id: \.offset) { index, section in
                                            Button {
                                                withAnimation(reduceMotion ? nil : .default) {
                                                    reader.scrollTo(index, anchor: .top)
                                                }
                                            } label: {
                                                Label(section.title, systemImage: "arrow.down")
                                            }
                                            .buttonStyle(.link)
                                        }
                                    }
                                }
                            }
                            sectionViews(document.sections)
                        }
                        if let pagination = document.pagination {
                            Divider()
                            PagePagination(data: pagination, workspace: workspace)
                        }
                    }.padding(24).frame(
                        maxWidth: document.sections.contains(where: \.resizable) ? .infinity : 1080, alignment: .leading
                    ).frame(maxWidth: .infinity)
                }.id(document.title).id(workspace.documentNavigation)
            }
        }
    }

    private var families: [String] {
        document.sections.map { $0.family ?? "" }.reduce(into: []) { if !$0.contains($1) { $0.append($1) } }
    }

    private func sectionViews(_ sections: [ComponentSection]) -> some View {
        ForEach(Array(sections.enumerated()), id: \.offset) { index, section in
            if let links = section.links {
                VStack(alignment: .leading, spacing: 8) {
                    Label(section.title, systemImage: section.symbol.map(ComponentSymbol.name) ?? "list.bullet")
                        .font(.title3.weight(.semibold)).accessibilityAddTraits(.isHeader)
                    if let description = section.description {
                        Text(description).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                    }
                    Divider()
                    if document.cards {
                        LazyVGrid(
                            columns: [GridItem(.adaptive(minimum: 128), spacing: 12, alignment: .leading)],
                            alignment: .leading, spacing: 8
                        ) {
                            ForEach(links, id: \.title) { link in
                                PageLinkButton(link: link, workspace: workspace).help(link.description ?? link.title)
                            }
                        }
                    } else {
                        ForEach(links, id: \.title) { link in
                            PageLinkButton(link: link, workspace: workspace)
                            if let description = link.description {
                                Text(description).font(.caption).foregroundStyle(.secondary)
                            }
                        }
                    }
                }.padding(16).frame(maxWidth: .infinity, alignment: .leading)
                    .background(.background.secondary, in: RoundedRectangle(cornerRadius: 10))
            } else {
                DocumentSectionView(section: section, workspace: workspace).id(index)
            }
        }
    }
}
