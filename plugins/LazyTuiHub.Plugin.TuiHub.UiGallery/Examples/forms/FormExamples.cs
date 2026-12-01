using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;

internal static class FormExamples
{
    public static IReadOnlyList<UiComponentSection> Folder(UiQuery query) =>
        [
            Specimen.Show(
                "Choose a directory",
                [
                    new UiInput(
                        new("directory", "Directory", Value: query.Filter("directory"), Kind: "folder"),
                        Live: true
                    ),
                ]
            ),
        ];

    public static IReadOnlyList<UiComponentSection> Form(UiQuery query) =>
        [
            Specimen.Show(
                "Aligned fields",
                [
                    new UiForm([
                        new("name", "Display name", Value: query.Filter("name")),
                        new(
                            "visibility",
                            "Visibility",
                            Value: query.Filters.GetValueOrDefault("visibility", "private"),
                            Choices: [new("private", "Private"), new("public", "Public")]
                        ),
                        new("path", "Working directory", Value: query.Filter("path"), Kind: "folder"),
                    ]),
                ]
            ),
        ];
}
