using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Library
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Game library",
                [new UiWorkspacePane("library", "Game library")],
                description: "Select a cover, inspect its sources and edit its metadata.",
                controls: [new UiWindowLink("Open game library", "library")]
            ) with
            {
                Usage = ((ScenarioPage)Open()).Usage,
            },
        ];

    public static IWorkspacePage Open()
    {
        var edit = new UiAction(
            "edit",
            "Edit Metadata",
            [
                new(
                    "title",
                    "Title",
                    Value: "Northern Observatory",
                    SourceValue: "Observatory",
                    SourceLabel: "Catalog"
                ),
                new("description", "Description", Kind: "multiline"),
            ],
            Role: "edit"
        );
        var match = new UiAction("identify", "Identify");
        var actions = new UiActionGroup(edit, match, [new("refresh", "Refresh")]);
        var items = Posters.Items();
        var details = items.ToDictionary(
            i => i.Id,
            i => new UiDetail(
                i.Title,
                "A collected edition from the sample library.",
                [
                    edit with
                    {
                        Fields = [edit.Fields![0] with { Value = i.Title }, edit.Fields[1]],
                    },
                    match,
                    .. actions.More,
                ],
                Sections:
                [
                    new(
                        "Sources",
                        [new(i.Id + "-source", "Local collection", "Installed on this device", Connected: true)]
                    ),
                ],
                Inspector: new UiInspector(actions)
            ),
            StringComparer.Ordinal
        );
        return new ScenarioPage(
            new UiPageContent(
                items,
                "No games in this view.",
                Presentation: "shelf",
                Filters:
                [
                    new("match", "Library", [new("all", "All games"), new("missing", "Needs match")], Sidebar: true),
                ]
            ),
            details
        );
    }
}
