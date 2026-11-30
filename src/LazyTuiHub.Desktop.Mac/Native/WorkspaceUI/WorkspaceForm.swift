import SwiftUI

struct FormRequest: Decodable, Identifiable {
    let id: Int64, action: Action, item: String
    let candidates: [Item]?, searching: Bool?
}

struct WorkspaceForm: View {
    let form: FormRequest
    let workspace: WorkspaceSession
    @State private var draft: [String: String]
    @FocusState private var focus: String?
    init(form: FormRequest, workspace: WorkspaceSession) {
        self.form = form
        self.workspace = workspace
        _draft = State(
            initialValue: Dictionary(
                uniqueKeysWithValues: (form.action.fields ?? []).map { ($0.id, $0.secret ? "" : $0.value ?? "") }))
    }
    private var modified: Bool { (form.action.fields ?? []).contains { draft[$0.id, default: ""] != ($0.value ?? "") } }
    private var request: FormRequest { workspace.form ?? form }
    private var lookup: Field? { form.action.fields?.first(where: { $0.kind == "lookup" }) }
    private var searchInputs: [String: String] { draft.filter { $0.key != lookup?.id } }
    var body: some View {
        let editing = form.action.role == "edit"
        VStack(alignment: .leading, spacing: 0) {
            VStack(alignment: .leading, spacing: 4) {
                Text(form.action.title).font(.headline)
                if editing {
                    Text("Personal changes override linked catalogs. Restore a field to follow its source again.").font(
                        .callout
                    ).foregroundStyle(.secondary)
                }
            }.padding(18)
            Divider()
            VStack(alignment: .leading, spacing: 12) {
                if let notice = form.action.dataLossNotice { Text(notice) }
                if let fields = form.action.fields, !fields.isEmpty {
                    if editing {
                        ScrollView { MetadataEditor(fields: fields, draft: $draft) }.frame(
                            minHeight: 200, idealHeight: 360, maxHeight: 400)
                    } else {
                        ViewThatFits(in: .vertical) {
                            fieldsView(fields)
                            ScrollView { fieldsView(fields) }
                        }
                    }
                }
                if workspace.submitting { ProgressView().controlSize(.small) }
                if !workspace.formError.isEmpty {
                    Text(workspace.formError).foregroundStyle(.red).textSelection(.enabled)
                }
            }.padding(18)
            Divider()
            HStack {
                Spacer()
                Button("Cancel") { workspace.dismissForm() }.keyboardShortcut(.cancelAction)
                if form.action.dataLossNotice == nil {
                    Button(editing ? "Save Changes" : form.action.title, action: submit).keyboardShortcut(
                        .defaultAction
                    )
                    .disabled(
                        workspace.submitting || (editing && !modified)
                            || (lookup.map { draft[$0.id, default: ""].isEmpty } ?? false))
                } else {
                    Button(form.action.title, role: .destructive, action: submit).disabled(workspace.submitting)
                }
            }.padding(14)
        }.frame(width: min(editing ? 600 : 440, max(340, (NSApp.mainWindow?.frame.width ?? 660) - 32)))
            .onAppear { focus = form.action.fields?.first?.id }
            .task(id: searchInputs) {
                guard let lookup else { return }
                draft[lookup.id] = ""
                do {
                    try await Task.sleep(for: .milliseconds(200))
                    workspace.lookup(searchInputs)
                } catch {}
            }
    }
    private func fieldsView(_ fields: [Field]) -> some View {
        Form {
            ForEach(fields) { field in
                let value = Binding(get: { draft[field.id, default: ""] }, set: { draft[field.id] = $0 })
                if field.secret {
                    SecureField(field.title, text: value).focused($focus, equals: field.id)
                } else if let choices = field.choices {
                    Picker(field.title, selection: value) { ForEach(choices) { Text($0.title).tag($0.id) } }
                } else if field.kind == "folder" {
                    LabeledContent(field.title) {
                        Text(value.wrappedValue).lineLimit(1).truncationMode(.middle)
                        Button("Choose…") {
                            let panel = NSOpenPanel()
                            panel.canChooseDirectories = true
                            panel.canChooseFiles = false
                            panel.begin { response in
                                if response == .OK, let path = panel.url?.path { value.wrappedValue = path }
                            }
                        }
                    }
                } else if field.kind == "lookup" {
                    if request.searching == true { ProgressView().controlSize(.small) }
                    List(
                        request.candidates ?? [],
                        selection: Binding<String?>(get: { draft[field.id] }, set: { draft[field.id] = $0 })
                    ) { item in
                        HStack {
                            if item.shelf?.artwork != nil { Cover(row: item).frame(width: 32) }
                            VStack(alignment: .leading) {
                                Text(item.title)
                                Text(item.subtitle).font(.caption).foregroundStyle(.secondary)
                            }
                        }.tag(item.id)
                    }.frame(minHeight: 120).accessibilityLabel(field.title)
                } else {
                    VStack(alignment: .leading) {
                        TextField(
                            field.title, text: value, prompt: field.sourceValue.map { Text($0) },
                            axis: field.kind == "multiline" ? .vertical : .horizontal
                        ).focused($focus, equals: field.id)
                        if let source = field.sourceValue {
                            Text(source.isEmpty ? "No source value" : "Source: " + source).font(.caption)
                                .foregroundStyle(.secondary).lineLimit(2)
                            Button("Restore Source Value") { value.wrappedValue = "" }.controlSize(.small).disabled(
                                value.wrappedValue.isEmpty)
                        }
                    }
                }
            }
        }.disabled(workspace.submitting)
    }
    private func submit() {
        if let editor = NSApp.keyWindow?.firstResponder as? NSTextView, editor.hasMarkedText() { return }
        var fields = draft
        if form.action.role == "edit" {
            for field in form.action.fields ?? []
            where field.sourceValue != nil && draft[field.id] == (field.value ?? "") {
                fields.removeValue(forKey: field.id)
            }
        }
        workspace.submit(fields)
    }
}
