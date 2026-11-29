import SwiftUI

struct FormRequest: Decodable, Identifiable {
    let id: Int64
    let action: Action
    let item: String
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
                uniqueKeysWithValues: (form.action.fields ?? []).map {
                    ($0.id, $0.secret ? "" : $0.value ?? "")
                }))
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            Text(form.action.title).font(.headline)
            if let notice = form.action.dataLossNotice { Text(notice).fixedSize(horizontal: false, vertical: true) }
            if let fields = form.action.fields, !fields.isEmpty {
                Form {
                    ForEach(fields) { field in
                        let value = Binding(get: { draft[field.id, default: ""] }, set: { draft[field.id] = $0 })
                        if field.secret {
                            SecureField(field.title, text: value).focused($focus, equals: field.id)
                        } else {
                            TextField(field.title, text: value).focused($focus, equals: field.id)
                        }
                    }
                }.disabled(workspace.submitting)
            }
            if !workspace.formError.isEmpty { Text(workspace.formError).foregroundStyle(.red) }
            HStack {
                Spacer()
                Button("Cancel") { workspace.dismissForm() }.keyboardShortcut(.cancelAction)
                if form.action.dataLossNotice == nil {
                    Button(form.action.title, action: submit).keyboardShortcut(.defaultAction)
                        .disabled(workspace.submitting)
                } else {
                    Button(form.action.title, role: .destructive, action: submit).disabled(workspace.submitting)
                }
            }
        }
        .padding(20).frame(minWidth: 360)
        .onAppear { focus = form.action.fields?.first?.id }
        .onChange(of: workspace.formError) { if !workspace.formError.isEmpty { focus = form.action.fields?.first?.id } }
    }

    private func submit() {
        if let editor = NSApp.keyWindow?.firstResponder as? NSTextView, editor.hasMarkedText() { return }
        workspace.submit(draft)
    }
}
