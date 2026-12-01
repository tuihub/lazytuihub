using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class SelectionControls
{
    public static IReadOnlyList<UiComponentSection> Checkbox(UiQuery query) =>
        [
            Specimen.Show(
                "Independent choices",
                [
                    new UiToggle("dates", "Include dates", query.Filter("dates") is "true"),
                    new UiToggle("names", "Include names", query.Filter("names") is not "false"),
                    new UiToggle("locked", "Unavailable option", Enabled: false),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Switch(UiQuery query) =>
        [
            Specimen.Show(
                "An immediate preference",
                [
                    new UiToggle("show-details", "Show details", query.Filter("show-details") is "true", Switch: true),
                    new UiText(
                        query.Filter("show-details") is "true" ? "Details are visible" : "Details are hidden",
                        UiTextStyle.Caption
                    ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Radio(UiQuery query)
    {
        var selected = query.Filters.GetValueOrDefault("size", "Medium");
        return
        [
            Specimen.Show(
                "Choose one size",
                [
                    new UiPicker(
                        new(
                            "size",
                            "Size",
                            Value: selected,
                            Choices: [new("Small", "Small"), new("Medium", "Medium"), new("Large", "Large")]
                        ),
                        UiPickerStyle.Radio
                    ),
                    new UiText("Size: " + selected, UiTextStyle.Caption),
                ]
            ),
        ];
    }

    public static IReadOnlyList<UiComponentSection> Segments(UiQuery query)
    {
        var selected = query.Filters.GetValueOrDefault("view", "summary");
        return
        [
            Specimen.Show(
                "Choose a view",
                [
                    new UiPicker(
                        new(
                            "view",
                            "View",
                            Value: selected,
                            Choices: [new("summary", "Summary"), new("details", "Details")]
                        ),
                        UiPickerStyle.Segmented
                    ),
                    new UiText(selected is "summary" ? "Summary view" : "Detailed view"),
                ]
            ),
            Specimen.Show(
                "Icon segments",
                [
                    new UiPicker(
                        new(
                            "mode",
                            "View",
                            Value: query.Filters.GetValueOrDefault("mode", "tiles"),
                            Choices: [new("tiles", "Tiles", UiSymbols.Grid), new("reading", "Reading", UiSymbols.Book)]
                        ),
                        UiPickerStyle.Segmented
                    ),
                ],
                description: "Switch views using the icon segments. Each keeps its accessible name."
            ),
        ];
    }
}
