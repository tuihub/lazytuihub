import SwiftUI

struct FormFields: View {
    let fields: [Field]
    @Binding var draft: [String: String]
    let focus: FocusState<String?>.Binding
    var body: some View {
        Grid(alignment: .leadingFirstTextBaseline, horizontalSpacing: 12, verticalSpacing: 12) {
            ForEach(fields) { field in
                GridRow {
                    Text(field.title + ":")
                        .font(.system(size: 13, weight: .medium))
                        .gridColumnAlignment(.trailing)
                    standardInput(field)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
            }
        }
    }

    @ViewBuilder
    private func standardInput(_ field: Field) -> some View {
        let value = Binding(get: { draft[field.id, default: ""] }, set: { draft[field.id] = $0 })
        if field.secret {
            SecureField(field.title, text: value)
                .labelsHidden()
                .textFieldStyle(.roundedBorder)
                .accessibilityLabel(field.title)
                .focused(focus, equals: field.id)
        } else if let choices = field.choices {
            Picker(field.title, selection: value) {
                ForEach(choices) { Text($0.title).tag($0.id) }
            }
            .labelsHidden()
            .accessibilityLabel(field.title)
        } else if field.kind == "folder" {
            FolderField(value: value)
        } else {
            VStack(alignment: .leading, spacing: 4) {
                TextField(
                    field.title,
                    text: value,
                    prompt: field.sourceValue.map { Text($0) },
                    axis: field.kind == "multiline" ? .vertical : .horizontal
                )
                .labelsHidden()
                .textFieldStyle(.roundedBorder)
                .accessibilityLabel(field.title)
                .focused(focus, equals: field.id)
                if let source = field.sourceValue {
                    HStack {
                        Text(source.isEmpty ? "No source value" : "Source: " + source)
                            .font(.caption)
                            .foregroundStyle(.secondary)
                            .lineLimit(2)
                        Spacer()
                        Button("Restore Source Value") { value.wrappedValue = "" }
                            .controlSize(.small)
                            .disabled(value.wrappedValue.isEmpty)
                    }
                }
            }
        }
    }

}

struct FolderField: View {
    let value: Binding<String>
    var body: some View {
        HStack(spacing: 8) {
            Text(value.wrappedValue.isEmpty ? "No folder selected" : value.wrappedValue)
                .font(.system(size: 12.5))
                .foregroundStyle(value.wrappedValue.isEmpty ? .tertiary : .primary)
                .lineLimit(1)
                .truncationMode(.middle)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 8)
                .padding(.vertical, 5)
                .background(.quaternary.opacity(0.45), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
            Button("Choose…") { chooseFolder(value) }
        }
    }
    private func chooseFolder(_ value: Binding<String>) {
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.begin { response in
            if response == .OK, let path = panel.url?.path {
                value.wrappedValue = path
            }
        }
    }

}

struct InlineForm: View {
    let fields: [Field]
    let workspace: WorkspaceSession
    @State private var draft: [String: String]
    @FocusState private var focus: String?
    init(fields: [Field], workspace: WorkspaceSession) {
        self.fields = fields
        self.workspace = workspace
        _draft = State(initialValue: Dictionary(uniqueKeysWithValues: fields.map { ($0.id, $0.value ?? "") }))
    }
    var body: some View {
        FormFields(fields: fields, draft: $draft, focus: $focus).onChange(of: draft) { before, after in
            for (id, value) in after where before[id] != value { workspace.setFilter(id, value: value) }
        }
    }
}
