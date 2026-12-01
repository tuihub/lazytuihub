using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Reader
{
    private const string Publication = "Workspace Journal";

    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                Publication,
                [new UiWorkspacePane("reader", Publication)],
                description: "Search the publication, open a story and mark it read.",
                controls: [new UiWindowLink("Open reader", "reader")]
            ) with
            {
                Usage = ((ScenarioPage)Open()).Usage,
            },
        ];

    public static IWorkspacePage Open()
    {
        var published = new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
        var articles = new[]
        {
            "An atlas of evening walks",
            "Restoring a mountain observatory",
            "The last coastal train",
        };
        var summaries = new[]
        {
            "Notes on reading a city at dusk.",
            "The shutters open again after six winters.",
            "A journey along the edge of the sea.",
        };
        var items = articles
            .Select(
                (title, index) =>
                    new UiItem(
                        title,
                        title,
                        summaries[index],
                        Byline: new(Publication, published.AddDays(-index), true)
                    )
            )
            .ToArray();
        var details = items.ToDictionary(
            i => i.Id,
            i => new UiDetail(
                i.Title,
                i.Subtitle,
                [new("read", "Mark Read", RetainDetail: true, Role: "toggleRead")],
                Blocks:
                [
                    new UiBlock(
                        "paragraph",
                        [new UiRun(i.Subtitle + " The journal follows the people who keep these places open.")]
                    ),
                ],
                Byline: i.Byline
            ),
            StringComparer.Ordinal
        );
        return new ScenarioPage(
            new UiPageContent(
                items,
                "No matching articles.",
                Presentation: "stream",
                Actions: [new("add-source", "Add source", [new("address", "Feed URL")], Icon: UiSymbols.Add)],
                Filters:
                [
                    new(
                        "status",
                        "Reading",
                        [
                            new("all", "All articles", Count: items.Length),
                            new("unread", "Unread"),
                            new(Publication, Publication, CopyValue: "https://example.org/journal/feed"),
                        ],
                        Sidebar: true,
                        TitleForSources: "Sources",
                        AddSource: new("add-source", "Add source")
                    ),
                ]
            ),
            details
        );
    }
}
