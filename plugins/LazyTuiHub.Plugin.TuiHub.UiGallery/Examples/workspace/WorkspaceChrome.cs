using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class WorkspaceChrome
{
    private const string ReaderKey = "reader",
        LibraryKey = "library";
    private const int Narrow = 560,
        ReadingSplit = 760,
        WithInspector = 840;

    public static IReadOnlyList<UiComponentSection> Toolbar(UiQuery _) =>
        [
            Specimen.Show(
                "Collection and selection commands",
                [new UiWorkspacePane(LibraryKey, "Collection")],
                controls: [new UiWindowLink("Open library toolbar", LibraryKey)],
                description: "Open the native window. Switch between shelf and table, change the sort order, enter search and select a title to make its actions available."
            ) with
            {
                Usage = ((ScenarioPage)Library.Open()).Usage,
            },
            Specimen.Show(
                "Reader commands",
                [new UiWorkspacePane(ReaderKey, "Reading")],
                controls: [new UiWindowLink("Open reader toolbar", ReaderKey)],
                description: "Select an article, mark it read and reload the collection. Narrow the window to see the back command."
            ) with
            {
                Usage = ((ScenarioPage)Reader.Open()).Usage,
            },
        ];

    public static IReadOnlyList<UiComponentSection> Sidebar(UiQuery _) =>
        [
            Specimen.Show(
                "Grouped destinations",
                [new UiWorkspacePane(ReaderKey, "Reading", ShowsNavigation: true)],
                controls: [new UiWindowLink("Open sidebar", ReaderKey)]
            ) with
            {
                Usage = ((ScenarioPage)Reader.Open()).Usage,
            },
        ];

    public static IReadOnlyList<UiComponentSection> Split(UiQuery _) =>
        [
            Specimen.Show(
                "Collection and detail",
                [new UiWorkspacePane(ReaderKey, "Reading")],
                Resizable: true,
                widths: [Narrow, ReadingSplit],
                controls: [new UiWindowLink("Open reader", ReaderKey)]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Inspector(UiQuery _) =>
        [
            Specimen.Show(
                "Selection and inspector",
                [new UiWorkspacePane(LibraryKey, "Collection")],
                Resizable: true,
                widths: [Narrow, WithInspector],
                controls: [new UiWindowLink("Open library", LibraryKey)]
            ) with
            {
                Usage = ((ScenarioPage)Library.Open()).Usage,
            },
        ];
}
