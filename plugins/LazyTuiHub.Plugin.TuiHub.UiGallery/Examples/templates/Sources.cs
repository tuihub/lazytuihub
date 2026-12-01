using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Sources
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Source accounts",
                [new UiWorkspacePane("sources", "Source accounts")],
                description: "Connect the archive account, then disconnect it again.",
                controls: [new UiWindowLink("Open source settings", "sources")]
            ) with
            {
                Usage = ((ScenarioPage)Open()).Usage,
            },
        ];

    public static IWorkspacePage Open()
    {
        UiRecord[] accounts =
        [
            new("online", "Workspace Journal", "Online account", [new("disconnect", "Disconnect")], Connected: true),
            new(
                "archive",
                "Archive account",
                "Account available to connect",
                [new("connect", "Connect")],
                Connected: false
            ),
        ];
        return new ScenarioPage(
            new UiPageContent(
                [],
                "",
                Presentation: "settings",
                Sections:
                [
                    new("Source accounts", accounts),
                    new("Local sources", [new("folder", "Library", "~/Games", Icon: UiSymbols.Folder)]),
                ]
            )
        );
    }
}
