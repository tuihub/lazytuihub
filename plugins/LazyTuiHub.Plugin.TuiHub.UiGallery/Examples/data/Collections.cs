using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Collections
{
    private const double ImportProgress = 0.4;
    private const string CountColumn = "count";

    public static IReadOnlyList<UiComponentSection> Properties(UiQuery _) =>
        [
            Specimen.Show(
                "Values and optional sources",
                [
                    new UiDescriptionList([
                        new("title", "Title", "Summer nights", Attribution: "Catalog"),
                        new("edition", "Edition", "Revised", Attribution: "Personal"),
                        new("year", "Year", "2026"),
                    ]),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> List(UiQuery query) =>
        [
            Specimen.Show(
                "Single selection",
                [
                    new UiList(
                        "row",
                        "Items",
                        [new("one", "First row"), new("two", "Second row")],
                        query.Selection("row")
                    ),
                ]
            ),
            Specimen.Show(
                "Multiple selection with details",
                [
                    new UiList(
                        "jobs",
                        "Import queue",
                        [
                            new(
                                "import",
                                "Import articles",
                                "Reading source",
                                ImportProgress,
                                new("Source A", DateTimeOffset.UnixEpoch, true)
                            ),
                            new("index", "Index collection", "Ready", 1),
                            new("sync", "Synchronize", "Waiting"),
                        ],
                        query.Selection("jobs"),
                        Multiple: true
                    ),
                    new UiText(string.Join(", ", query.Selection("jobs")), UiTextStyle.Caption),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Table(UiQuery query) =>
        [
            Specimen.Show(
                "Sort and select",
                [
                    new UiTable(
                        "selected",
                        "Example table",
                        [new("name", "Name"), new(CountColumn, "Count", Numeric: true)],
                        [
                            new(
                                "alpha",
                                new Dictionary<string, string>(StringComparer.Ordinal)
                                {
                                    ["name"] = "Alpha",
                                    [CountColumn] = "20",
                                }
                            ),
                            new(
                                "beta",
                                new Dictionary<string, string>(StringComparer.Ordinal)
                                {
                                    ["name"] = "Beta",
                                    [CountColumn] = "3",
                                }
                            ),
                            new(
                                "gamma",
                                new Dictionary<string, string>(StringComparer.Ordinal)
                                {
                                    ["name"] = "Gamma",
                                    [CountColumn] = "12",
                                }
                            ),
                        ],
                        query.Filter("selected")
                    ),
                    new UiText("Selected: " + query.Filter("selected"), UiTextStyle.Caption),
                ],
                description: "Click a column heading to sort. Select a row and reverse the order to see the selection follow its key."
            ),
        ];
}
