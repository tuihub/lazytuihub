using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Records
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Row anatomy",
                [
                    new UiRecordCard(
                        new(
                            "record",
                            "Primary label",
                            "Secondary description",
                            [new("open", "Open")],
                            Icon: UiSymbols.Folder
                        )
                    ),
                ],
                description: "Inspect the leading icon, label pair and trailing command."
            ),
            Specimen.Show(
                "Text under constraint",
                [
                    new UiRecordCard(new("short", "Short label", "Supporting text", [new("open", "Open")])),
                    new UiRecordCard(
                        new(
                            "long",
                            "A long primary label that reaches the trailing command",
                            "A longer secondary description",
                            [new("open", "Open")]
                        )
                    ),
                ],
                description: "Compare how much space the two labels receive beside the same command."
            ),
        ];
}
