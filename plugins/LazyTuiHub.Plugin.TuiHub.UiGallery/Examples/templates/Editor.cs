using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Editor
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Game metadata",
                [new UiWorkspacePane("editor", "Game metadata")],
                description: "Edit a personal title, restore the catalog value or cancel your changes.",
                controls: [new UiWindowLink("Edit sample metadata", "editor", InitialAction: "edit")]
            ) with
            {
                Usage = ((ScenarioPage)Open()).Usage,
            },
        ];

    public static IWorkspacePage Open()
    {
        const string sampleTitle = "Glass Harbor";
        var edit = new UiAction(
            "edit",
            "Edit Metadata",
            [
                new("title", "Title", Value: sampleTitle, SourceValue: sampleTitle, SourceLabel: "Catalog"),
                new("description", "Description", Kind: "multiline"),
                new("categories", "Categories", Kind: "tags"),
            ],
            Role: "edit"
        );
        return new ScenarioPage(
            new UiPageContent([new("harbor", sampleTitle)], "", Actions: [edit]),
            new Dictionary<string, UiDetail>(StringComparer.Ordinal)
            {
                ["harbor"] = new(sampleTitle, "Sample metadata", [edit]),
            }
        );
    }
}
