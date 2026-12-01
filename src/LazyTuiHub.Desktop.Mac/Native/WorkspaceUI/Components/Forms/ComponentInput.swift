import SwiftUI

struct ComponentInput: View {
    let field: Field
    let error: String?
    let live: Bool
    let commit: (String) -> Void
    @State private var draft: [String: String]
    @FocusState private var editing: Bool

    init(field: Field, error: String?, live: Bool, commit: @escaping (String) -> Void) {
        self.field = field
        self.error = error
        self.live = live
        self.commit = commit
        _draft = State(initialValue: [field.id: field.value ?? ""])
    }

    var body: some View {
        VStack(alignment: .leading) {
            if field.kind == "search" {
                NativeSearchField(title: field.title, text: value).frame(maxWidth: 340)
            } else if field.kind == "folder" {
                LabeledContent(field.title) { FolderField(value: value) }
            } else if field.sourceValue != nil || field.kind == "tags" || field.kind == "multiline" {
                MetadataEditor(fields: [field], draft: $draft)
            } else {
                LabeledContent {
                    Group {
                        if field.secret { SecureField("", text: value) } else { TextField("", text: value) }
                    }.accessibilityLabel(field.title).focused($editing)
                } label: {
                    Text(field.title)
                }
                .frame(maxWidth: 440, alignment: .leading)
            }
            if let error { Text(error).font(.caption).foregroundStyle(.red) }
        }
        .onSubmit { if !live { commit(value.wrappedValue) } }
        .onChange(of: value.wrappedValue) {
            if live || field.kind == "folder", value.wrappedValue != (field.value ?? ""),
                (NSApp.keyWindow?.firstResponder as? NSTextView)?.hasMarkedText() != true
            {
                commit(value.wrappedValue)
            }
        }
        .onChange(of: field.value) { if !(live && editing) { draft[field.id] = field.value ?? "" } }
    }

    private var value: Binding<String> {
        Binding(get: { draft[field.id, default: ""] }, set: { draft[field.id] = $0 })
    }
}
