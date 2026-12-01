import SwiftUI

enum ValueControl: Decodable {
    struct ToggleValue: Decodable {
        let id, title: String
        let value, enabled: Bool
        let `switch`: Bool
    }
    struct NumberValue: Decodable {
        let id, title: String
        let value, minimum, maximum, step: Double
        let stepper: Bool
    }
    case toggle(ToggleValue)
    case number(NumberValue)
    private enum Key: String, CodingKey { case type = "$type" }

    init(from decoder: Decoder) throws {
        let kind = try decoder.container(keyedBy: Key.self).decode(String.self, forKey: .type)
        if kind == "toggle" {
            self = try .toggle(ToggleValue(from: decoder))
        } else {
            self = try .number(NumberValue(from: decoder))
        }
    }
}

struct ValueControlView: View {
    let control: ValueControl
    let commit: (String, String) -> Void
    var body: some View {
        switch control {
        case .toggle(let item):
            let control = Toggle(item.title, isOn: Binding(get: { item.value }, set: { commit(item.id, String($0)) }))
            Group {
                if item.switch { control.toggleStyle(.switch) } else { control.toggleStyle(.checkbox) }
            }.disabled(!item.enabled).accessibilityLabel(item.title)
        case .number(let item):
            NumberControl(item: item) { commit(item.id, String($0)) }
        }
    }
}

private struct NumberControl: View {
    let item: ValueControl.NumberValue
    let commit: (Double) -> Void
    @State private var draft: Double?
    @State private var tracking = false
    var body: some View {
        let value = draft ?? item.value
        if item.minimum < item.maximum && item.step > 0 {
            HStack {
                if item.stepper {
                    Stepper(
                        item.title, value: Binding(get: { value }, set: { commit($0) }),
                        in: item.minimum...item.maximum, step: item.step)
                } else {
                    Slider(
                        value: Binding(get: { value }, set: { if tracking { draft = $0 } else { commit($0) } }),
                        in: item.minimum...item.maximum, step: item.step
                    ) {
                        Text(item.title)
                    } onEditingChanged: { editing in
                        tracking = editing
                        if !editing, let draft {
                            commit(draft)
                            self.draft = nil
                        }
                    }
                }
                Text(value, format: .number).monospacedDigit()
            }.frame(maxWidth: 340, alignment: .leading)
        } else {
            LabeledContent(item.title) { Text(value, format: .number) }
        }
    }
}
