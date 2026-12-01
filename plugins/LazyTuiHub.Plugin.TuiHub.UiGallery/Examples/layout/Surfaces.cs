using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Surfaces
{
    public static IReadOnlyList<UiComponentSection> Divider(UiQuery _) =>
        [
            Specimen.Show(
                "Separate related groups",
                [new UiText("First group"), new UiDivider(), new UiText("Second group")]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Card(UiQuery _) =>
        [
            Specimen.Show(
                "A titled surface",
                [new UiCard("Selection", [new UiText("Two items selected"), new UiButton(new("inspect", "Inspect"))])]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Disclosure(UiQuery query) =>
        [
            Specimen.Show(
                "Reveal details inline",
                [
                    new UiDisclosure(
                        "Show options",
                        [new UiToggle("summary", "Include summary", query.Filter("summary") is "true")]
                    ),
                ],
                description: "Expand the disclosure to edit the option without leaving the page."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Popover(UiQuery _) =>
        [
            Specimen.Show(
                "Open an anchored panel",
                [
                    new UiPopover(
                        "Show information",
                        [new UiText("Selection", UiTextStyle.Title), new UiText("Applies to the current selection.")]
                    ),
                ],
                previewPanel: true,
                description: "Open the popover, then dismiss it with Escape or a click outside."
            ),
        ];
}
