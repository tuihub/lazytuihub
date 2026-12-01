using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class FrameExamples
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery query) => [.. Alignment(), .. Padding(query)];

    private static IReadOnlyList<UiComponentSection> Alignment() =>
        [
            Specimen.Show(
                "Leading, center and trailing",
                [
                    new UiFrame(new UiBadge("Leading")),
                    new UiFrame(new UiBadge("Center"), UiAlignment.Center),
                    new UiFrame(new UiBadge("Trailing"), UiAlignment.Trailing),
                ],
                Resizable: true,
                description: "The three labels share the same viewport. Resize it and follow their anchors."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Padding(UiQuery _)
    {
        const double inset = 16;
        return
        [
            Specimen.Show(
                "Content inset",
                [
                    new UiCard("No inset", [new UiFrame(new UiBadge("Content"))]),
                    new UiCard("Additional inset", [new UiFrame(new UiBadge("Content"), Padding: inset)]),
                ],
                description: "Compare the space between the content and the surrounding surface."
            ),
        ];
    }
}
