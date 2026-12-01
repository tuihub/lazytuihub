using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Composition
{
    private const int CellMeasure = 160;
    private const int TwoColumns = CellMeasure * 2;
    private const int ThreeColumns = CellMeasure * 3;
    private const int FourColumns = CellMeasure * 4;
    private const string Short = "Short";

    public static IReadOnlyList<UiComponentSection> Grid(UiQuery _) =>
        [
            Specimen.Show(
                "Equal-width grid",
                [
                    new UiGroup(
                        "",
                        [
                            new UiCard("Cell 1", [new UiText(Short)]),
                            new UiCard("Cell 2", [new UiText("A longer label wraps inside its own column")]),
                            new UiCard("Cell 3", [new UiText(Short)]),
                            new UiCard("Cell 4", [new UiText(Short)]),
                            new UiCard("Cell 5", [new UiText("Longer label")]),
                            new UiCard("Cell 6", [new UiText(Short)]),
                        ],
                        UiArrangement.Grid
                    ),
                ],
                Resizable: true,
                widths: [CellMeasure, TwoColumns, ThreeColumns, FourColumns],
                startWidth: FourColumns,
                description: "Each track gets an equal share of the available width. Follow Cell 5 as the number of columns changes."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Row(UiQuery _) =>
        [
            Specimen.Show(
                "Row to stack",
                [
                    new UiGroup(
                        "",
                        [
                            new UiCard("A · Leading", [new UiText("First in reading order")]),
                            new UiCard("B · Middle", [new UiText("Second in reading order")]),
                            new UiCard("C · Trailing", [new UiText("Last in reading order")]),
                        ],
                        UiArrangement.Row
                    ),
                ],
                Resizable: true,
                description: "When the three slots no longer fit side by side, they stack in the same order."
            ),
            Specimen.Show(
                "Keep groups together",
                [
                    new UiGroup(
                        "",
                        [
                            new UiGroup("Group A", [new UiBadge("Label A"), new UiBadge("Value A")]),
                            new UiGroup("Group B", [new UiBadge("Label B"), new UiBadge("Value B")]),
                            new UiGroup("Group C", [new UiBadge("Label C"), new UiBadge("Value C")]),
                        ],
                        UiArrangement.Row
                    ),
                ],
                Resizable: true,
                description: "The outer row reflows. Each label and value stays in its own stack."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Stack(UiQuery _) =>
        [
            Specimen.Show(
                "Vertical reading order",
                [
                    new UiGroup(
                        "",
                        [
                            new UiCard("First", [new UiText("Leading edge")]),
                            new UiCard("Second", [new UiText("The next item follows below")]),
                            new UiCard("Third", [new UiText("Full column width")]),
                        ]
                    ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Wrap(UiQuery _) =>
        [
            Specimen.Show(
                "Wrap individual items",
                [
                    new UiGroup(
                        "",
                        [
                            new UiBadge("First"),
                            new UiBadge("A longer second item"),
                            new UiBadge("Third"),
                            new UiBadge("Fourth"),
                            new UiBadge("Fifth"),
                        ],
                        UiArrangement.Wrap
                    ),
                ],
                Resizable: true,
                description: "Each item keeps its intrinsic width. Narrow the viewport to move items onto the next line."
            ),
        ];
}
