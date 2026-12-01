using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Buttons
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Emphasis",
                [
                    new UiGroup("Primary", [new UiButton(new("save", "Save"), Prominent: true)]),
                    new UiGroup(
                        "Destructive",
                        [new UiButton(new("delete", "Delete", DataLossNotice: "Delete this example item?"))]
                    ),
                    new UiGroup("Standard", [new UiButton(new("save-standard", "Save"))]),
                    new UiGroup(
                        "Unavailable",
                        [new UiButton(new("unavailable", "Save", Enabled: false), Prominent: true)]
                    ),
                ],
                Horizontal: true,
                description: "Compare the same command at different levels of emphasis. Activate either enabled button to see which command ran."
            ),
            Specimen.Show(
                "Icons and text",
                [
                    new UiButton(new("add", "Add", Icon: UiSymbols.Add)),
                    new UiButton(new("add-icon", "Add", Icon: UiSymbols.Add), IconOnly: true),
                    new UiMenu("Add from", [new("folder", "Folder"), new("account", "URL")]),
                ],
                Horizontal: true,
                description: "Check the symbol against the text baseline. Tab between controls and use Space to open the menu."
            ),
            Specimen.Show(
                "Long labels",
                [
                    new UiButton(new("index", "Apply changes to all selected items"), Prominent: true),
                    new UiButton(new("later", "Apply later")),
                ],
                Horizontal: true,
                Resizable: true,
                description: "Reduce the available width and compare where the second command moves."
            ),
        ];
}
