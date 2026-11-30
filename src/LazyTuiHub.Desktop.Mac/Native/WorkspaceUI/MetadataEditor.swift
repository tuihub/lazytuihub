import SwiftUI

struct MetadataEditor: View {
    let fields: [Field]
    @Binding var draft: [String: String]
    @State private var newTag = ""
    @FocusState private var focused: String?
    var body: some View {
        Grid(alignment: .topLeading, horizontalSpacing: 12, verticalSpacing: 14) {
            ForEach(fields) { field in
                GridRow {
                    Text(field.title).gridColumnAlignment(.trailing).padding(.top, 4)
                    VStack(alignment: .leading, spacing: 4) {
                        input(field)
                        if let source = field.sourceValue, !source.isEmpty || !draft[field.id, default: ""].isEmpty {
                            HStack(alignment: .firstTextBaseline) {
                                Text(sourceDescription(field)).font(.caption).foregroundStyle(.secondary).lineLimit(2)
                                Spacer(minLength: 3)
                                if !draft[field.id, default: ""].isEmpty {
                                    Button("Restore Source") { draft[field.id] = "" }.controlSize(.small).help(source)
                                }
                            }
                        }
                    }.frame(maxWidth: .infinity, alignment: .leading)
                }
            }
        }.frame(maxWidth: .infinity, alignment: .leading).padding(2).onAppear { focused = fields.first?.id }
    }
    private func sourceDescription(_ field: Field) -> String {
        let label = field.sourceLabel ?? "Source"
        if draft[field.id, default: ""].isEmpty { return "Following " + label }
        return
            (field.sourceValue?.isEmpty == false
            ? "Personal override · " + label + " · " + (field.sourceValue ?? "") : "Personal override")
    }
    @ViewBuilder private func input(_ field: Field) -> some View {
        let value = Binding(get: { draft[field.id, default: ""] }, set: { draft[field.id] = $0 })
        if field.kind == "tags" {
            let tags = value.wrappedValue.split(separator: ",").map { $0.trimmingCharacters(in: .whitespaces) }.filter {
                !$0.isEmpty
            }
            TagFlow {
                ForEach(Array(tags.enumerated()), id: \.offset) { i, tag in
                    Button {
                        var next = tags
                        next.remove(at: i)
                        value.wrappedValue = next.joined(separator: ", ")
                    } label: {
                        HStack(spacing: 4) {
                            Text(tag)
                            Image(systemName: "xmark").font(.caption2)
                        }
                    }.buttonStyle(.borderless).padding(.horizontal, 7).padding(.vertical, 3).background(
                        .tint.opacity(0.12), in: Capsule()
                    ).accessibilityLabel("Remove " + tag)
                }
                HStack(spacing: 3) {
                    TextField("New tag", text: $newTag).frame(width: 75).onSubmit { addTag(tags, value) }
                    Button("Add tag", systemImage: "plus") { addTag(tags, value) }.labelStyle(.iconOnly).disabled(
                        newTag.trimmingCharacters(in: .whitespaces).isEmpty)
                }
            }
        } else {
            TextField(
                field.title, text: value, prompt: field.sourceValue.map { Text($0) },
                axis: field.kind == "multiline" ? .vertical : .horizontal
            )
            .labelsHidden().lineLimit(field.kind == "multiline" ? 3...6 : 1...1).focused($focused, equals: field.id)
        }
    }
    private func addTag(_ tags: [String], _ value: Binding<String>) {
        let name = newTag.trimmingCharacters(in: .whitespaces)
        if !name.isEmpty && !tags.contains(name) { value.wrappedValue = (tags + [name]).joined(separator: ", ") }
        newTag = ""
    }
}

private struct TagFlow: Layout {
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        layout(subviews, width: proposal.width ?? .infinity, origin: .zero, place: false)
    }
    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        _ = layout(subviews, width: bounds.width, origin: bounds.origin, place: true)
    }
    private func layout(_ views: Subviews, width: CGFloat, origin: CGPoint, place: Bool) -> CGSize {
        var x: CGFloat = 0
        var y: CGFloat = 0
        var line: CGFloat = 0
        var w: CGFloat = 0
        for view in views {
            let size = view.sizeThatFits(.unspecified)
            if x > 0 && x + size.width > width {
                x = 0
                y += line + 5
                line = 0
            }
            if place {
                view.place(at: CGPoint(x: origin.x + x, y: origin.y + y), anchor: .topLeading, proposal: .unspecified)
            }
            line = max(line, size.height)
            w = max(w, x + size.width)
            x += size.width + 6
        }
        return CGSize(width: w, height: y + line)
    }
}
