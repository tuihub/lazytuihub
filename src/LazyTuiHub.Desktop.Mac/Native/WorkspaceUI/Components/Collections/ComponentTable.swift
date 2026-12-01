import SwiftUI

struct ComponentTable: View {
    struct Data: Decodable {
        struct Column: Decodable, Identifiable {
            let id, title: String
            let numeric: Bool
        }
        struct Row: Decodable, Identifiable {
            let id: String
            let cells: [String: String]
        }
        let id, title: String
        let columns: [Column]
        let rows: [Row]
        let selection: String?
    }
    struct ColumnOrder: SortComparator {
        let column: String
        var order = SortOrder.forward
        func compare(_ lhs: Data.Row, _ rhs: Data.Row) -> ComparisonResult {
            let left = lhs.cells[column] ?? ""
            let right = rhs.cells[column] ?? ""
            return order == .forward ? left.localizedStandardCompare(right) : right.localizedStandardCompare(left)
        }
    }
    let data: Data
    let select: (String?) -> Void
    @State private var order: [ColumnOrder] = []
    var body: some View {
        Table(
            data.rows.sorted(using: order), selection: Binding(get: { data.selection }, set: { select($0) }),
            sortOrder: $order
        ) {
            TableColumnForEach(data.columns) { column in
                TableColumn(Text(column.title), sortUsing: ColumnOrder(column: column.id)) { row in
                    if column.numeric {
                        Text(row.cells[column.id] ?? "").monospacedDigit().frame(
                            maxWidth: .infinity, alignment: .trailing)
                    } else {
                        Text(row.cells[column.id] ?? "").lineLimit(1)
                    }
                }
            }
        }.frame(minHeight: 160).accessibilityLabel(data.title)
    }
}
