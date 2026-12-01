enum ComponentSymbol {
    static func name(_ symbol: String) -> String {
        switch symbol {
        case "ActionIconAdd": "plus"
        case "ActionIconFolder": "folder"
        case "ActionIconOnline": "cloud"
        case "ActionIconAvailable": "checkmark.circle"
        case "ActionIconAttention": "exclamationmark.triangle"
        case "ActionIconUnknown": "minus.circle"
        case "ActionIconDownload": "arrow.down.circle"
        case "ActionIconBook": "book"
        case "ActionIconGames": "gamecontroller"
        case "ActionIconGrid": "square.grid.2x2"
        case "ActionIconSearch": "magnifyingglass"
        case "ActionIconWorkflow": "point.3.connected.trianglepath.dotted"
        case "ActionIconPlugin": "puzzlepiece.extension"
        case "ActionIconAccount": "person.crop.circle"
        default: symbol
        }
    }
}
