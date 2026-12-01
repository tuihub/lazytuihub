import SwiftUI

enum Component: Decodable {
    case article(Detail)
    case group(String, [Component], String)
    case workspacePane(String, String, Bool)
    case text(String, String, String?)
    case button(Action, prominent: Bool, iconOnly: Bool)
    indirect case menu(String, [Action], Component?)
    case actions(ActionGroup)
    case input(Field, error: String?, live: Bool, enabled: Bool)
    case picker(Field, String)
    case control(ValueControl)
    indirect case container(String, [Component], String)
    case divider
    case badge(String, String?, String)
    case list(ComponentList.Data)
    case form([Field])
    case descriptions([Record])
    case breadcrumbs(BreadcrumbData)
    case pagination(PaginationData)
    case external(String, URL)
    case toast(String, Action?)
    case table(ComponentTable.Data)
    case tabs(TabPages.Data)
    indirect case frame(Component, String, CGFloat)
    case feedback(FeedbackContent)
    case progress(String, Double?)
    case record(Record)
    case poster(Item, String)
    case link(String, [String: String])
    case window(String, String, String?)
    case code(String, String)

    private enum Key: String, CodingKey {
        case fields, detail, target, records, destination, retry
        case type = "$type"
        case text, style, symbol, action, prominent, iconOnly, enabled, title, actions, field, error, fraction
        case content, alignment, padding, tone, message, description
        case live, showsNavigation, query, children, arrangement, record, item, filters, key, source, initialAction
    }

    init(from decoder: Decoder) throws {
        let data = try decoder.container(keyedBy: Key.self)
        func string(_ key: Key) throws -> String { try data.decode(String.self, forKey: key) }
        let type = try string(.type)
        switch type {
        case "article": self = try .article(data.decode(Detail.self, forKey: .detail))
        case "group":
            self = try .group(string(.title), data.decode([Component].self, forKey: .children), string(.arrangement))
        case "text": self = try .text(string(.text), string(.style), data.decodeIfPresent(String.self, forKey: .symbol))
        case "button":
            self = try .button(
                data.decode(Action.self, forKey: .action), prominent: data.decode(Bool.self, forKey: .prominent),
                iconOnly: data.decode(Bool.self, forKey: .iconOnly))
        case "menu":
            self = try .menu(
                string(.title), data.decode([Action].self, forKey: .actions),
                data.decodeIfPresent(Component.self, forKey: .target))
        case "actionGroup": self = try .actions(ActionGroup(from: decoder))
        case "input":
            self = try .input(
                data.decode(Field.self, forKey: .field), error: data.decodeIfPresent(String.self, forKey: .error),
                live: data.decode(Bool.self, forKey: .live), enabled: data.decode(Bool.self, forKey: .enabled))
        case "picker": self = try .picker(data.decode(Field.self, forKey: .field), string(.style))
        case "toggle", "numberInput": self = try .control(ValueControl(from: decoder))
        case "card", "disclosure", "popover":
            self = try .container(string(.title), data.decode([Component].self, forKey: .children), type)
        case "divider": self = .divider
        case "badge":
            self = try .badge(string(.text), data.decodeIfPresent(String.self, forKey: .symbol), string(.tone))
        case "list": self = try .list(ComponentList.Data(from: decoder))
        case "form": self = try .form(data.decode([Field].self, forKey: .fields))
        case "descriptionList": self = try .descriptions(data.decode([Record].self, forKey: .records))
        case "toast": self = try .toast(string(.message), data.decodeIfPresent(Action.self, forKey: .retry))
        case "frame":
            self = try .frame(
                data.decode(Component.self, forKey: .content), string(.alignment),
                data.decode(CGFloat.self, forKey: .padding))
        case "table": self = try .table(ComponentTable.Data(from: decoder))
        case "notice", "emptyState": self = try .feedback(FeedbackContent(from: decoder))
        case "progress": self = try .progress(string(.title), data.decodeIfPresent(Double.self, forKey: .fraction))
        case "recordCard": self = try .record(data.decode(Record.self, forKey: .record))
        case "poster": self = try .poster(data.decode(Item.self, forKey: .item), string(.query))
        case "code": self = try .code(string(.source), string(.title))
        default: self = try Self.navigation(type, from: decoder, data: data)
        }
    }

    private static func navigation(_ type: String, from decoder: Decoder, data: KeyedDecodingContainer<Key>) throws
        -> Component
    {
        func string(_ key: Key) throws -> String { try data.decode(String.self, forKey: key) }
        switch type {
        case "breadcrumbs": return try .breadcrumbs(BreadcrumbData(from: decoder))
        case "pagination": return try .pagination(PaginationData(from: decoder))
        case "tabs": return try .tabs(TabPages.Data(from: decoder))
        case "externalLink": return try .external(string(.title), data.decode(URL.self, forKey: .destination))
        case "pageLink": return try .link(string(.title), data.decode([String: String].self, forKey: .filters))
        case "windowLink":
            return try .window(string(.title), string(.key), data.decodeIfPresent(String.self, forKey: .initialAction))
        case "workspacePane":
            return try .workspacePane(string(.key), string(.title), data.decode(Bool.self, forKey: .showsNavigation))
        default:
            throw DecodingError.dataCorruptedError(
                forKey: .type, in: data, debugDescription: "Unknown Universal component")
        }
    }
}

struct ComponentSection: Decodable {
    let title: String
    let content: [Component]
    let horizontal, resizable: Bool
    let links: [PageLink]?
    let description, symbol, family: String?
    let widths: [Int]?
    let startWidth: Int?
    let showsSpacing, previewPanel: Bool?
    let controls: [Component]?
    let usage: DocumentCode?
}

struct DocumentCode: Decodable { let source, title: String }

struct Document: Decodable {
    let title, summary: String
    let sections: [ComponentSection]
    let breadcrumbs: BreadcrumbData?
    let pagination: PaginationData?
    let contract: String?
    let reset: PageLink?
    let cards: Bool
}
