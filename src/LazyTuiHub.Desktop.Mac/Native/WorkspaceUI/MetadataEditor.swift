import SwiftUI

struct MetadataEditor: View {
    let fields: [Field]
    @Binding var draft: [String: String]
    @State private var addingTag = false
    @State private var newTag = ""
    @FocusState private var focused: String?
    @FocusState private var tagInputFocused: Bool

    var body: some View {
        Grid(alignment: .leadingFirstTextBaseline, horizontalSpacing: 14, verticalSpacing: 14) {
            ForEach(fields) { field in
                GridRow(alignment: field.kind == "multiline" || field.kind == "tags" ? .top : .firstTextBaseline) {
                    Text(field.title + ":")
                        .font(.system(size: 13, weight: .medium))
                        .foregroundStyle(.primary)
                        .gridColumnAlignment(.trailing)
                        .padding(.top, field.kind == "multiline" ? 6 : (field.kind == "tags" ? 4 : 0))
                    VStack(alignment: .leading, spacing: 5) {
                        input(field)
                        provenanceRow(field)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .onAppear { focused = fields.first?.id }
    }

    @ViewBuilder
    private func provenanceRow(_ field: Field) -> some View {
        let current = draft[field.id, default: ""]
        if let source = field.sourceValue, !source.isEmpty || !current.isEmpty {
            let isOverridden = !current.isEmpty
            let label = field.sourceLabel ?? "Source"
            HStack(alignment: .center, spacing: 8) {
                Text(provenanceText(overridden: isOverridden, label: label, source: source))
                    .font(.system(size: 11.5))
                    .foregroundStyle(isOverridden ? AnyShapeStyle(.tint) : AnyShapeStyle(.secondary))
                    .lineLimit(2)
                Spacer(minLength: 4)
                if isOverridden {
                    Button {
                        draft[field.id] = ""
                    } label: {
                        HStack(spacing: 4) {
                            Image(systemName: "arrow.counterclockwise")
                                .font(.system(size: 10, weight: .semibold))
                            Text("Restore Source")
                        }
                        .font(.system(size: 11.5, weight: .medium))
                        .foregroundStyle(.tint)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 3.5)
                        .background(.tint.opacity(0.12), in: Capsule())
                    }
                    .buttonStyle(.plain)
                    .help(source.isEmpty ? "Clear personal override" : "Restore upstream value: \(source)")
                }
            }
        }
    }

    private func provenanceText(overridden: Bool, label: String, source: String) -> String {
        if !overridden { return "Following \(label)" }
        return source.isEmpty ? "Personal override" : "Personal override · Upstream \(label): “\(source)”"
    }

    @ViewBuilder
    private func input(_ field: Field) -> some View {
        let value = Binding(get: { draft[field.id, default: ""] }, set: { draft[field.id] = $0 })
        if field.kind == "tags" {
            tagEditor(value)
        } else if field.kind == "multiline" {
            TextField(
                field.title,
                text: value,
                prompt: field.sourceValue.map { Text($0) },
                axis: .vertical
            )
            .labelsHidden()
            .textFieldStyle(.plain)
            .font(.system(size: 13))
            .lineSpacing(3)
            .lineLimit(3...6)
            .padding(.horizontal, 9)
            .padding(.vertical, 7)
            .background(Color(nsColor: .textBackgroundColor), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
            .overlay {
                RoundedRectangle(cornerRadius: 6, style: .continuous)
                    .strokeBorder(.primary.opacity(0.16), lineWidth: 0.75)
            }
            .accessibilityLabel(field.title)
            .focused($focused, equals: field.id)
        } else {
            TextField(
                field.title,
                text: value,
                prompt: field.sourceValue.map { Text($0) }
            )
            .labelsHidden()
            .textFieldStyle(.roundedBorder)
            .accessibilityLabel(field.title)
            .focused($focused, equals: field.id)
        }
    }

    private func tagEditor(_ value: Binding<String>) -> some View {
        let tags = value.wrappedValue
            .split(separator: ",")
            .map { $0.trimmingCharacters(in: .whitespaces) }
            .filter { !$0.isEmpty }

        return WrappingLayout {
            ForEach(Array(tags.enumerated()), id: \.offset) { index, tag in
                Button {
                    var next = tags
                    next.remove(at: index)
                    value.wrappedValue = next.joined(separator: ", ")
                } label: {
                    HStack(spacing: 4) {
                        Text(tag)
                        Image(systemName: "xmark")
                            .font(.system(size: 9.5, weight: .semibold))
                            .opacity(0.75)
                    }
                    .font(.system(size: 12, weight: .medium))
                    .foregroundStyle(.tint)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 4)
                    .background(.tint.opacity(0.14), in: Capsule())
                }
                .buttonStyle(.plain)
                .accessibilityLabel("Remove " + tag)
            }

            if addingTag {
                HStack(spacing: 4) {
                    TextField("Category", text: $newTag)
                        .labelsHidden()
                        .textFieldStyle(.plain)
                        .font(.system(size: 12))
                        .frame(width: 92)
                        .focused($tagInputFocused)
                        .onSubmit {
                            commitTag(tags, value)
                        }
                    Button {
                        commitTag(tags, value)
                    } label: {
                        Image(systemName: "checkmark")
                            .font(.system(size: 10, weight: .semibold))
                            .foregroundStyle(.tint)
                    }
                    .buttonStyle(.plain)
                    .disabled(newTag.trimmingCharacters(in: .whitespaces).isEmpty)
                    .accessibilityLabel("Add category")
                }
                .padding(.horizontal, 10)
                .padding(.vertical, 3.5)
                .background(Color(nsColor: .textBackgroundColor), in: Capsule())
                .overlay {
                    Capsule().strokeBorder(Color.accentColor.opacity(0.6), lineWidth: 1)
                }
            } else {
                Button {
                    addingTag = true
                    tagInputFocused = true
                } label: {
                    HStack(spacing: 4) {
                        Image(systemName: "plus")
                            .font(.system(size: 10, weight: .semibold))
                        Text("Add Category")
                    }
                    .font(.system(size: 12, weight: .medium))
                    .foregroundStyle(.secondary)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 4)
                    .background(.quaternary.opacity(0.55), in: Capsule())
                    .overlay {
                        Capsule().strokeBorder(.primary.opacity(0.10), lineWidth: 0.5)
                    }
                }
                .buttonStyle(.plain)
            }
        }
    }

    private func commitTag(_ tags: [String], _ value: Binding<String>) {
        let name = newTag.trimmingCharacters(in: .whitespaces)
        if !name.isEmpty && !tags.contains(name) {
            value.wrappedValue = (tags + [name]).joined(separator: ", ")
        }
        newTag = ""
        addingTag = false
    }
}
