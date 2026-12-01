import SwiftUI

struct FormRequest: Decodable, Identifiable {
    let id: Int64, action: Action, item: String
    let candidates: [Item]?, searching: Bool?
}

struct WorkspaceForm: View {
    let form: FormRequest
    let workspace: WorkspaceSession
    let preview: Bool
    @State private var draft: [String: String]
    @FocusState private var focus: String?

    init(form: FormRequest, workspace: WorkspaceSession, preview: Bool = false) {
        self.preview = preview
        self.form = form
        self.workspace = workspace
        _draft = State(
            initialValue: Dictionary(
                uniqueKeysWithValues: (form.action.fields ?? []).map { ($0.id, $0.secret ? "" : $0.value ?? "") }
            )
        )
    }

    private var isEditing: Bool { form.action.role == "edit" }
    private var isDestructive: Bool { form.action.dataLossNotice != nil }
    private var modified: Bool {
        (form.action.fields ?? []).contains { draft[$0.id, default: ""] != ($0.value ?? "") }
    }
    private var request: FormRequest { preview ? form : workspace.form ?? form }
    private var lookup: Field? { form.action.fields?.first(where: { $0.kind == "lookup" }) }
    private var searchInputs: [String: String] { draft.filter { $0.key != lookup?.id } }

    private var sheetWidth: CGFloat {
        let ideal: CGFloat = isEditing ? 600 : (lookup != nil ? 520 : 440)
        let hostWidth = NSApp.mainWindow?.frame.width ?? 660
        return min(ideal, max(340, hostWidth - 36))
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            sheetHeader
            Divider()
            sheetContent
            Divider()
            sheetFooter
        }
        .frame(idealWidth: sheetWidth, maxWidth: sheetWidth)
        .onAppear { if !preview { focus = form.action.fields?.first?.id } }
        .task(id: searchInputs) {
            guard !preview, let lookup else { return }
            draft[lookup.id] = ""
            do {
                try await Task.sleep(for: .milliseconds(200))
                workspace.lookup(searchInputs)
            } catch {}
        }
    }

    private var sheetHeader: some View {
        HStack(alignment: .top, spacing: 12) {
            if isDestructive {
                Image(systemName: "exclamationmark.triangle.fill")
                    .font(.system(size: 22))
                    .foregroundStyle(.orange)
                    .padding(.top, 1)
            }
            VStack(alignment: .leading, spacing: 4) {
                Text(form.action.title)
                    .font(.system(size: 16.5, weight: .bold))
                if isEditing {
                    Text("Personal changes override linked catalogs. Restore a field to follow its source again.")
                        .font(.system(size: 12.5))
                        .foregroundStyle(.secondary)
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, 24)
        .padding(.vertical, 18)
    }

    private var sheetContent: some View {
        VStack(alignment: .leading, spacing: 14) {
            if let notice = form.action.dataLossNotice {
                Text(notice)
                    .font(.system(size: 13))
                    .lineSpacing(3)
                    .foregroundStyle(.secondary)
            }

            if let fields = form.action.fields, !fields.isEmpty {
                if isEditing {
                    ViewThatFits(in: .vertical) {
                        MetadataEditor(fields: fields, draft: $draft)
                        ScrollView {
                            MetadataEditor(fields: fields, draft: $draft)
                                .padding(.trailing, 10)
                        }
                        .frame(maxHeight: 420)
                    }
                } else if lookup != nil {
                    lookupFieldsView(fields)
                } else {
                    ViewThatFits(in: .vertical) {
                        standardFieldsView(fields)
                        ScrollView { standardFieldsView(fields) }
                            .frame(maxHeight: 380)
                    }
                }
            }

            if !preview && !workspace.formError.isEmpty {
                HStack(alignment: .top, spacing: 8) {
                    Image(systemName: "exclamationmark.circle.fill")
                        .foregroundStyle(.red)
                        .padding(.top, 1)
                    Text(workspace.formError)
                        .font(.system(size: 12.5))
                        .foregroundStyle(.red)
                        .textSelection(.enabled)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                .padding(.horizontal, 12)
                .padding(.vertical, 9)
                .background(.red.opacity(0.09), in: RoundedRectangle(cornerRadius: 8, style: .continuous))
                .overlay {
                    RoundedRectangle(cornerRadius: 8, style: .continuous)
                        .strokeBorder(.red.opacity(0.24), lineWidth: 0.75)
                }
            }
        }
        .padding(.horizontal, 24)
        .padding(.vertical, 18)
        .disabled(workspace.submitting)
    }

    private var sheetFooter: some View {
        HStack(spacing: 10) {
            if workspace.submitting {
                ProgressView()
                    .controlSize(.small)
                Text("Working…")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            } else if isEditing {
                Text("Press Esc to cancel · Validation errors keep your draft")
                    .font(.system(size: 11.5))
                    .foregroundStyle(.tertiary)
                    .lineLimit(1)
            }
            Spacer(minLength: 8)
            Button("Cancel") { workspace.dismissForm() }
                .keyboardShortcut(preview ? nil : .cancelAction)
            if isDestructive {
                Button(form.action.title, role: .destructive, action: submit)
                    .disabled(workspace.submitting)
            } else {
                Button(isEditing ? "Save Changes" : form.action.title, action: submit)
                    .buttonStyle(.borderedProminent)
                    .keyboardShortcut(preview ? nil : .defaultAction)
                    .disabled(
                        workspace.submitting || (isEditing && !modified)
                            || (lookup.map { draft[$0.id, default: ""].isEmpty } ?? false)
                    )
            }
        }
        .padding(.horizontal, 24)
        .padding(.vertical, 14)
    }

    private func standardFieldsView(_ fields: [Field]) -> some View {
        FormFields(fields: fields, draft: $draft, focus: $focus)
    }

    private func lookupFieldsView(_ fields: [Field]) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            let controls = fields.filter { $0.kind != "lookup" }
            if !controls.isEmpty {
                standardFieldsView(controls)
            }
            if let lookupField = lookup {
                VStack(alignment: .leading, spacing: 6) {
                    HStack(spacing: 6) {
                        Text(lookupField.title)
                            .font(.system(size: 12.5, weight: .semibold))
                            .foregroundStyle(.secondary)
                        if request.searching == true {
                            ProgressView().controlSize(.mini)
                        }
                        Spacer()
                        if let count = request.candidates?.count, request.searching != true {
                            Text("\(count) \(count == 1 ? "match" : "matches")")
                                .font(.caption)
                                .monospacedDigit()
                                .foregroundStyle(.tertiary)
                        }
                    }
                    List(
                        request.candidates ?? [],
                        selection: Binding<String?>(
                            get: { draft[lookupField.id] },
                            set: { draft[lookupField.id] = $0 ?? "" }
                        )
                    ) { item in
                        HStack(spacing: 10) {
                            if item.shelf?.artwork != nil {
                                Cover(row: item, compact: true)
                                    .frame(width: 34)
                            }
                            VStack(alignment: .leading, spacing: 2) {
                                Text(item.title)
                                    .font(.system(size: 13, weight: .medium))
                                    .lineLimit(1)
                                if !item.subtitle.isEmpty {
                                    Text(item.subtitle)
                                        .font(.caption)
                                        .foregroundStyle(.secondary)
                                        .lineLimit(2)
                                }
                            }
                        }
                        .padding(.vertical, 3)
                        .tag(item.id)
                    }
                    .frame(height: 220)
                    .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                    .overlay {
                        RoundedRectangle(cornerRadius: 8, style: .continuous)
                            .strokeBorder(.primary.opacity(0.12), lineWidth: 0.75)
                    }
                    .accessibilityLabel(lookupField.title)
                }
            }
        }
    }

    private func submit() {
        if let editor = NSApp.keyWindow?.firstResponder as? NSTextView, editor.hasMarkedText() { return }
        var fields = draft
        if isEditing {
            for field in form.action.fields ?? []
            where field.sourceValue != nil && draft[field.id] == (field.value ?? "") {
                fields.removeValue(forKey: field.id)
            }
        }
        workspace.submit(fields)
    }
}
