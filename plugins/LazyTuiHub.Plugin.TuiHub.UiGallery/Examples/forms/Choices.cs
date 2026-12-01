using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class Choices
{
    public static IReadOnlyList<UiComponentSection> Build(UiQuery query)
    {
        var source = query.Filter("source") is "remote" ? "remote" : "local";
        return
        [
            Specimen.Show(
                "Selected option",
                [
                    new UiPicker(
                        new(
                            "source",
                            "Location",
                            Value: source,
                            Choices: [new("local", "Local"), new("remote", "Remote")]
                        )
                    ),
                    new UiText("Selected: " + source, UiTextStyle.Caption),
                ],
                description: "Switch with the keyboard or pointer. The value below the control is the committed choice."
            ),
            Specimen.Show(
                "Long option names",
                [
                    new UiPicker(
                        new(
                            "edition",
                            "Edition",
                            Value: query.Filter("edition") is "archive" ? "archive" : "current",
                            Choices:
                            [
                                new("current", "Current"),
                                new("archive", "A longer option label · 複数行の選択肢"),
                            ]
                        )
                    ),
                ]
            ),
        ];
    }
}
