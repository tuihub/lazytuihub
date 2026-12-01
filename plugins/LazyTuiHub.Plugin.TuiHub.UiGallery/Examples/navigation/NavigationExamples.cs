using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class NavigationExamples
{
    private const string SummaryTab = "summary";
    private static readonly Uri AppleGuidelines = new("https://developer.apple.com/design/human-interface-guidelines/");

    public static IReadOnlyList<UiComponentSection> Breadcrumbs(UiQuery _) =>
        [
            Specimen.Show(
                "Ancestors and current location",
                [
                    new UiBreadcrumbs(
                        [
                            UiPageLink.ToFilter("UI Gallery", GalleryPage.Entry, "overview"),
                            UiPageLink.ToFilter("Game library", GalleryPage.Entry, "library"),
                        ],
                        "Details"
                    ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Pagination(UiQuery _) =>
        [
            Specimen.Show(
                "Adjacent destinations",
                [
                    new UiPagination(
                        UiPageLink.ToFilter("Link", GalleryPage.Entry, "link"),
                        UiPageLink.ToFilter("Sidebar", GalleryPage.Entry, "sidebar")
                    ),
                ]
            ),
            Specimen.Show(
                "First page",
                [new UiPagination(null, UiPageLink.ToFilter("Colors & tones", GalleryPage.Entry, "colors"))]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Links(UiQuery _) =>
        [
            Specimen.Show(
                "Workspace and external destinations",
                [
                    UiPageLink.ToFilter("Open Button", GalleryPage.Entry, "buttons"),
                    new UiExternalLink("Apple Human Interface Guidelines", AppleGuidelines),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> TabStyles(UiQuery query) =>
        [
            .. Tabs(query),
            Specimen.Show(
                "Tab strip",
                [
                    new UiTabs(
                        "strip",
                        "Record",
                        [
                            new(SummaryTab, "Summary", [new UiText("Summary panel")]),
                            new("history", "History", [new UiText("History panel")]),
                        ],
                        query.Filters.GetValueOrDefault("strip", SummaryTab),
                        UiTabStyle.Strip
                    ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Tabs(UiQuery query) =>
        [
            Specimen.Show(
                "Switch between sibling panels",
                [
                    new UiTabs(
                        "panel",
                        "Panels",
                        [
                            new(SummaryTab, "Summary", [new UiText("Summary panel", UiTextStyle.Title)]),
                            new(
                                "details",
                                "Details",
                                [new UiText("Detail panel", UiTextStyle.Title), new UiButton(new("inspect", "Inspect"))]
                            ),
                        ],
                        query.Filters.GetValueOrDefault("panel", SummaryTab)
                    ),
                ]
            ),
        ];
}
