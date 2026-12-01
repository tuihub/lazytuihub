using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class SemanticColor
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Status roles",
                [
                    new UiGroup("Positive", [new UiText("Available", UiTextStyle.Positive, UiSymbols.Available)]),
                    new UiGroup("Warning", [new UiText("Needs attention", UiTextStyle.Warning, UiSymbols.Attention)]),
                    new UiGroup("Error", [new UiText("Failed", UiTextStyle.Danger, UiSymbols.Attention)]),
                    new UiGroup("Secondary", [new UiText("Unknown", UiTextStyle.Caption, UiSymbols.Unknown)]),
                ],
                Horizontal: true,
                description: "Each status carries both a symbol and a label."
            ),
            Specimen.Show(
                "Primary, secondary and accent",
                [
                    new UiText("Status", UiTextStyle.Body, UiSymbols.Online),
                    new UiText("Status", UiTextStyle.Caption, UiSymbols.Online),
                    new UiText("Status", UiTextStyle.Accent, UiSymbols.Online),
                ],
                Horizontal: true
            ),
        ];
}
