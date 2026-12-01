using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Labels
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "With and without a symbol",
                [
                    new UiGroup("Text", [new UiText("Folder")]),
                    new UiGroup("Symbol and text", [new UiText("Folder", Symbol: UiSymbols.Folder)]),
                    new UiGroup("Supporting text", [new UiText("Folder", UiTextStyle.Caption, UiSymbols.Folder)]),
                ],
                Horizontal: true,
                description: "Compare the same name and baseline with a leading symbol and a secondary type role."
            ),
            Specimen.Show(
                "Wrapping a long label",
                [
                    new UiText("A long label with a second language · 複数行にわたるラベル"),
                    new UiText("A long label with a second language · 複数行にわたるラベル", Symbol: UiSymbols.Folder),
                ],
                Resizable: true,
                description: "Narrow both labels together. Inspect the first line, the leading symbol and where the following lines begin."
            ),
        ];
}
