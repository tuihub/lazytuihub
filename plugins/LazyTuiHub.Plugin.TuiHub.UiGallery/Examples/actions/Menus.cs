using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Menus
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "A command beside its menu",
                [
                    new UiButton(new("refresh", "Refresh"), Prominent: true),
                    new UiMenu(
                        "More actions",
                        [
                            new("open-folder", "Open", Icon: UiSymbols.Folder),
                            new("duplicate", "Duplicate"),
                            new("remove", "Remove item", DataLossNotice: "Remove this item?"),
                        ]
                    ),
                ],
                Horizontal: true,
                description: "Compare the button and menu on one line. Open More actions with the keyboard and try the confirmation for Remove item."
            ),
            Specimen.Show(
                "Context menu",
                [
                    new UiMenu(
                        "Item actions",
                        [new("inspect", "Inspect"), new("copy", "Copy")],
                        Target: new UiCard("Item", [new UiText("Secondary-click this item to open its commands.")])
                    ),
                ]
            ),
            Specimen.Show(
                "Available and disabled commands",
                [
                    new UiGroup(
                        "With selection",
                        [new UiMenu("More actions", [new("sync", "Copy"), new("duplicate", "Duplicate")])]
                    ),
                    new UiGroup(
                        "Without selection",
                        [
                            new UiMenu(
                                "More actions",
                                [new("sync-offline", "Copy", Enabled: false), new("select", "Select all")]
                            ),
                        ]
                    ),
                ],
                Horizontal: true,
                description: "Open each menu and compare the first command. A disabled command stays in place."
            ),
        ];
}
