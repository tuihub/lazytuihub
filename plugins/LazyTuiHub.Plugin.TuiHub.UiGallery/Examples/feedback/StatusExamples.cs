using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class StatusExamples
{
    public static IReadOnlyList<UiComponentSection> Toast(UiQuery _) =>
        [
            Specimen.Show("Message", [new UiToast("Changes saved")]),
            Specimen.Show("Recovery", [new UiToast("Could not finish the request.", new("retry", "Retry"))]),
        ];

    public static IReadOnlyList<UiComponentSection> Badges(UiQuery _) =>
        [
            Specimen.Show(
                "Meaning at a glance",
                [
                    new UiGroup(
                        "",
                        [
                            new UiBadge("Draft"),
                            new UiBadge("12"),
                            new UiBadge("Ready", UiSymbols.Available, UiTextStyle.Positive),
                            new UiBadge("Review", UiSymbols.Attention, UiTextStyle.Warning),
                        ],
                        UiArrangement.Wrap
                    ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Banners(UiQuery query) =>
        [
            Specimen.Show(
                "Information and recovery",
                [
                    new UiNotice("Information", "The collection is up to date."),
                    new UiNotice("Import failed", "A record could not be read.", UiNoticeTone.Error),
                    new UiNotice("Changes saved", "Your edits are available.", UiNoticeTone.Success),
                    query.Filter("retry") is "true"
                        ? new UiNotice("Connection restored", "The request completed.", UiNoticeTone.Success)
                        : new UiNotice(
                            "Connection interrupted",
                            "Retry the request when the connection returns.",
                            UiNoticeTone.Warning,
                            new("retry", "Retry")
                        ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Empty(UiQuery query) =>
        [
            Specimen.Show(
                "Empty collection",
                [
                    query.Filter("create") is "true"
                        ? (UiComponent)new UiRecordCard(new("first", "First item", "Ready"))
                        : new UiEmptyState(
                            "No items yet",
                            "Add the first item to populate this collection.",
                            UiSymbols.Folder,
                            new("create", "Add item"),
                            new("import", "Import item")
                        ),
                ]
            ),
            Specimen.Show(
                "No matches",
                [
                    query.Filter("clear") is "true"
                        ? (UiComponent)new UiText("Showing all items")
                        : new UiEmptyState(
                            "No matching items",
                            "Try changing the current filters.",
                            UiSymbols.Unknown,
                            new("clear", "Clear filters")
                        ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Loading(UiQuery _) =>
        [
            Specimen.Show(
                "Unknown duration",
                [new UiProgress("Loading items")],
                description: "The activity indicator communicates work in progress when a total is unavailable."
            ),
        ];
}
