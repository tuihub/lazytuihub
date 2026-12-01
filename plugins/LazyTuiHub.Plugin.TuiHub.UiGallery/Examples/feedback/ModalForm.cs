using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class ModalForm
{
    public static IReadOnlyList<UiComponentSection> Examples(UiQuery query) => [.. Form(query), .. Lookup(query)];

    public static IReadOnlyList<UiComponentSection> Form(UiQuery _) =>
        [
            Specimen.Show(
                "Edit a value",
                [new UiButton(new("edit-value", "Edit value", [new("value", "Value"), new("note", "Note")]))],
                previewPanel: true,
                description: "Open the form, enter a value, then submit or cancel."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Lookup(UiQuery _) =>
        [
            Specimen.Show(
                "Look up a candidate",
                [
                    new UiButton(
                        new(
                            "find-candidate",
                            "Choose candidate",
                            [new("term", "Search"), new("candidate", "Candidates", Kind: "lookup")]
                        )
                    ),
                ],
                previewPanel: true,
                description: "Type a term to filter the candidates. Select one to submit its identifier."
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Confirmation(UiQuery query) =>
        [
            Specimen.Show(
                "Confirm or cancel",
                [
                    new UiText(query.Filter("cleared") is "true" ? "No items selected" : "Three items selected"),
                    new UiButton(
                        new("clear-example", "Clear selection", DataLossNotice: "This clears the sample selection.")
                    ),
                ],
                previewPanel: true,
                description: "Cancel to keep the selection, or confirm to clear it."
            ),
        ];
}
