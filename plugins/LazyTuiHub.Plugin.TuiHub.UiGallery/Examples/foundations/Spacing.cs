using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Spacing
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery _) =>
        [
            Specimen.Show(
                "Within a group",
                [new UiGroup("", [new UiBadge("Label"), new UiBadge("Value")])],
                showsSpacing: true,
                description: "The narrow strip between these slots is the native stack spacing."
            ),
            Specimen.Show(
                "Between groups",
                [
                    new UiGroup("Group A", [new UiBadge("Label A"), new UiBadge("Value A")]),
                    new UiGroup("Group B", [new UiBadge("Label B"), new UiBadge("Value B")]),
                ],
                Horizontal: true,
                showsSpacing: true,
                description: "Compare the gaps inside each pair with the space that separates groups."
            ),
            Specimen.Show(
                "Content insets",
                [
                    new UiCard("Default surface", [new UiBadge("Content")]),
                    new UiCard("With an extra 12 pt", [new UiFrame(new UiBadge("Content"), Padding: 12)]),
                ],
                Horizontal: true
            ),
        ];
}
